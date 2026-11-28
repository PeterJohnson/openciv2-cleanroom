#!/usr/bin/env python3
"""Drive desktop N04 setup, handoffs, passwords and classic HOT save/load.

Run on an isolated virtual display. Classic installation inputs are text data;
this is an implementation regression, not original-game interchange evidence.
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
    parser.add_argument('--probe', type=Path, default=identity.ROOT / 'tests/OpenCiv2.FoundationProbe/bin/Release/net11.0/OpenCiv2.FoundationProbe.dll')
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    args = parser.parse_args()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    content = {str(p.resolve()): identity.sha(p) for p in args.content.iterdir() if p.is_file() and p.name.lower() in leaves}
    artifacts = {str(p.resolve()): identity.sha(p) for parent in [Path(args.adapter[-1]).resolve().parent, args.probe.resolve().parent]
                 for p in parent.rglob('*') if p.is_file() and p.suffix != '.pdb'}
    checks = []
    with tempfile.TemporaryDirectory(prefix='oc2-hotseat-') as directory, open(str(args.output) + '.log', 'w') as log:
        root = Path(directory); observation = root / 'state.json'; storage = root / 'storage'
        command = [*args.adapter, '--observe', str(observation), '--storage-directory', str(storage), '--renderer-settings', str(root / 'renderer.json')]
        process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT)
        driver = X11()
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
                Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
                subprocess.run(['import', '-window', str(window), str(args.output) + '.failure.png'], timeout=10)
                raise RuntimeError('Hotseat UI timeout')

            wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned native window')
            driver.wait_placement(window)

            def click(name, group='controls'):
                last = None; since = time.monotonic()
                def stable(s):
                    nonlocal last, since
                    box = s.get(group, {}).get(name)
                    if box != last: last = box; since = time.monotonic()
                    return box and box['enabled'] and box['height'] > 0 and time.monotonic() - since >= .12
                state = wait(stable)
                driver.click(window, state[group][name])

            def type_text(value):
                for char in value:
                    if char == '_': driver.chord('Shift_L', 'minus')
                    elif char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))

            def enter(name, value):
                click(name); driver.chord('Control_L', 'a'); type_text(value)

            def question(name):
                return wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'] == name
                            and (s.get('controls', {}).get('accept') or {}).get('height', 0) > 0)

            def choose(name, choice):
                state = question(name)
                index = next(i for i, row in enumerate(state['prompt']['Options']) if row['Id'] == choice)
                click('options'); driver.key('Home')
                for _ in range(index): driver.key('Down')
                driver.key('Return'); click('accept')

            enter('directory', str(args.content.resolve())); enter('seed', '99'); click('hotseat'); click('start')
            question('size'); click('cancel-setup')
            wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'])
            checks.append({'name': 'cancelled-hotseat-candidate'})
            click('start'); choose('size', 0); choose('difficulty', 2); choose('opponents', 4)
            choose('barbarians', 0); choose('rules', 0)
            state = question('hotseat-options')
            assert not state['controls']['chat']['enabled'] and not state['controls']['simultaneous']['enabled']
            click('accept'); choose('hotseat-timer', 1)
            state = question('hotseat-count')
            two = next(row['Id'] for row in state['prompt']['Options'] if row['Label'] == '2')
            choose('hotseat-count', two)
            tribes = []
            for name in ('Seat One', 'Seat Two'):
                choose('gender', 0); state = question('hotseat-tribe')
                tribe = state['prompt']['Options'][0]['Id']; assert tribe not in tribes; tribes.append(tribe)
                choose('hotseat-tribe', tribe); question('names'); enter('leader', name); click('accept'); choose('style', 0)
            checks.append({'name': 'two-player-roster', 'tribes': tribes})
            secrets = {'Seat One': 'SeatSecretOne', 'Seat Two': 'SeatSecretTwo'}
            password_handoff_checked = False
            password_captured = False

            def secret_reply(value):
                nonlocal password_captured
                click('password', 'handoffControls'); driver.chord('Control_L', 'a'); type_text(value)
                # Observations carry control bounds, never the entered secret.
                if value:
                    assert value not in json.dumps(read())
                    if not password_captured:
                        driver.chord('Control_L', 'z') # Secret fields have no undo history.
                        subprocess.run(['import', '-window', str(window), str(args.output) + '.password.png'], check=True, timeout=10)
                        password_captured = True
                click('continue', 'handoffControls')

            def password_prompt(fragment):
                return wait(lambda s: (s.get('handoff') or '').startswith('Change password for ')
                            and fragment in (s.get('handoffText') or ''))

            def set_password(name):
                click('password'); password_prompt('new password')
                secret_reply(secrets[name]); password_prompt('Password changed.')
                click('continue', 'handoffControls')
                wait(lambda s: not s.get('handoff') and (s.get('play') or {}).get('CanAct'))
                checks.append({'name': 'password-set-' + name.replace(' ', '-').lower()})

            def playable(name, forbidden_prompt=None):
                nonlocal password_handoff_checked
                for _ in range(50):
                    state = wait(lambda s: s.get('kind') == 'hotseat' and
                                 (s.get('handoff') or (s.get('play') or {}).get('CanAct')
                                  or ((s.get('command') or {}).get('Interaction') and s.get('choices'))))
                    if state.get('handoff'):
                        assert state['play'] is None and state['cities'] is None and state['command'] is None
                        assert state['cursor'] is None and not state['mapDrawn']
                        if 'ended' in state['handoff']: raise RuntimeError(state['handoffText'])
                        old = (state['handoff'], state['handoffText'])
                        if 'password' in (state.get('handoffControls') or {}):
                            if not password_handoff_checked:
                                secret_reply(secrets[name].lower())
                                rejected = wait(lambda s: 'Incorrect password' in (s.get('handoffText') or ''))
                                assert rejected['play'] is None and not rejected['mapDrawn']
                                checks.append({'name': 'incorrect-handoff-remains-concealed', 'state': rejected})
                                password_handoff_checked = True
                                old = (rejected['handoff'], rejected['handoffText'])
                            secret_reply(secrets[name])
                        else:
                            click('continue', 'handoffControls')
                        wait(lambda s: (s.get('handoff'), s.get('handoffText')) != old)
                        continue
                    if (state.get('play') or {}).get('CanAct'):
                        assert state['play']['Ruler'] == name, state['play']['Ruler']
                        return state
                    interaction = state['command']['Interaction']
                    spec = interaction['Spec']
                    if forbidden_prompt:
                        assert forbidden_prompt not in spec['Prompt']
                    choice = spec['DefaultChoice'] if spec['DefaultChoice'] is not None else spec['Choices'][0]
                    Path(str(args.output) + '.decision.json').write_text(json.dumps(state, indent=2))
                    click(str(choice), 'choices')
                    wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != interaction['Id'])
                raise RuntimeError('Hotseat startup exceeded its decision budget')

            first = playable('Seat One')
            set_password('Seat One')
            click('password'); password_prompt('current password'); secret_reply(secrets['Seat One'].lower())
            password_prompt('Incorrect password'); click('continue', 'handoffControls')
            wait(lambda s: not s.get('handoff') and (s.get('play') or {}).get('CanAct'))
            click('password'); password_prompt('current password'); secret_reply(secrets['Seat One'])
            password_prompt('new password'); click('cancel', 'handoffControls')
            wait(lambda s: not s.get('handoff') and (s.get('play') or {}).get('CanAct'))
            checks.append({'name': 'incorrect-old-password-and-cancelled-change'})
            position = first['play']['Units'][0]['Unit']['Position']; click('locate')
            first = wait(lambda s: s.get('cursor') == position and s.get('mapDrawn'))
            checks.append({'name': 'first-authenticated-player', 'state': first})
            Path(str(args.output) + '.first.json').write_text(json.dumps(first, indent=2))
            subprocess.run(['import', '-window', str(window), str(args.output) + '.first.png'], check=True, timeout=10)
            click('city.found')
            state = wait(lambda s: s.get('textInput') and (s.get('command') or {}).get('Interaction'))
            driver.click(window, state['textInput']); driver.chord('Control_L', 'a'); type_text('Hidden One')
            click('0', 'choices')
            # This fixture starts with one settler. Founding consumes the last
            # active unit, so N04 proceeds automatically to the next player.
            wait(lambda s: s.get('handoff'))
            second = playable('Seat Two')
            set_password('Seat Two')
            assert 'Hidden One' not in json.dumps(second)
            checks.append({'name': 'second-player-private-view', 'state': second})
            click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
            saved = storage / 'Generated.HOT'; assert saved.is_file()
            Path(str(args.output) + '.HOT').write_bytes(saved.read_bytes())
            checks.append({'name': 'classic-hot-save', 'sha256': identity.sha(saved)})
            subprocess.run(['import', '-window', str(window), str(args.output) + '.second.png'], check=True, timeout=10)
            # Actual N03 expiry on the dispatcher drives the next concealed handoff.
            state = wait(lambda s: s.get('handoff'), seconds=45)
            assert not state['mapDrawn'] and state['cities'] is None
            checks.append({'name': 'native-timer-handoff', 'state': state})
            returned = playable('Seat One')
            assert any(c['Name'] == 'Hidden One' for c in returned['cities']['Records'])
            checks.append({'name': 'restored-first-player-view', 'state': returned})
            assert password_handoff_checked
            click('password'); password_prompt('current password'); secret_reply(secrets['Seat One'])
            password_prompt('new password'); secret_reply('')
            wait(lambda s: not s.get('handoff') and (s.get('play') or {}).get('CanAct'))
            checks.append({'name': 'password-cleared'})
            click('new-game'); wait(lambda s: s.get('kind') == 'new-game-setup')
            click('return'); playable('Seat One')
            checks.append({'name': 'return-from-new-game'})
            # Author load-time events over the real saved HOT through the same
            # F06 fixture helper used by the ordinary desktop load driver.
            bad = root / 'bad.HOT'; bad.write_bytes(b'not a save')
            scenario_dir = root / 'scenario'; scenario_dir.mkdir(); scenario = scenario_dir / 'scenario.HOT'
            fixture_command = ['dotnet', str(args.probe), '--desktop-load-scenario', str(saved), str(scenario)]
            subprocess.run(fixture_command, check=True, stdout=log, stderr=subprocess.STDOUT)
            load_message = 'Private loaded hotseat message'
            events = scenario_dir / 'EVENTS.TXT'
            events.write_text('@BEGINEVENTS\n@IF\nScenarioLoaded\n@THEN\nText\n' + load_message + '\nENDTEXT\nJustOnce\n@ENDIF\n@ENDEVENTS\n')
            authored = {'scenario': identity.sha(scenario), 'events': events.read_text(), 'command': fixture_command}

            def load(path):
                click('new-game'); wait(lambda s: s.get('kind') == 'new-game-setup')
                enter('directory', str(args.content.resolve())); enter('seed', '99')
                enter('load-path', str(path)); click('hotseat'); click('load')

            load(bad)
            wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'] and 'could not be read' in s.get('message', ''))
            click('return'); preserved = playable('Seat One')
            assert any(c['Name'] == 'Hidden One' for c in preserved['cities']['Records'])
            checks.append({'name': 'failed-hot-load-preserves-game'})

            def private_load(wrong=False):
                load(scenario)
                gate = wait(lambda s: s.get('kind') == 'hotseat' and not s.get('ready') and 'password' in (s.get('handoffControls') or {}))
                assert gate['play'] is None and gate['cities'] is None and not gate['mapDrawn']
                if wrong:
                    secret_reply(secrets['Seat Two'].lower())
                    rejected = wait(lambda s: 'Incorrect password' in (s.get('handoffText') or ''))
                    assert not rejected['ready'] and rejected['play'] is None and not rejected['mapDrawn']
                    checks.append({'name': 'private-load-password-rejection', 'state': rejected})
                secret_reply(secrets['Seat Two'])
                decision = wait(lambda s: load_message in (((s.get('command') or {}).get('Interaction') or {}).get('Spec') or {}).get('Prompt', ''))
                assert not decision['ready'] and not decision['controls']['save']['enabled']
                assert 'Hidden One' not in json.dumps(decision)
                return decision

            decision = private_load(wrong=True)
            subprocess.run(['import', '-window', str(window), str(args.output) + '.load-decision.png'], check=True, timeout=10)
            click('cancel-load')
            wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'])
            click('return'); preserved = playable('Seat One')
            assert any(c['Name'] == 'Hidden One' for c in preserved['cities']['Records'])
            checks.append({'name': 'cancelled-private-load-preserves-game'})
            decision = private_load()
            click('0', 'choices')
            wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != decision['command']['Interaction']['Id'])
            loaded = playable('Seat Two')
            assert loaded['ready'] and loaded['play']['Turn'] == second['play']['Turn']
            assert 'Hidden One' not in json.dumps(loaded)
            click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
            resumed_file = storage / 'Loaded.HOT'; assert resumed_file.is_file()
            Path(str(args.output) + '.loaded.HOT').write_bytes(resumed_file.read_bytes())
            checks.append({'name': 'loaded-hot-resumes-saved-seat', 'state': loaded, 'sha256': identity.sha(resumed_file)})
            load(resumed_file); resumed = playable('Seat Two', forbidden_prompt=load_message)
            assert resumed['ready'] and resumed['play']['Turn'] == loaded['play']['Turn']
            checks.append({'name': 'consumed-hot-load-event-not-repeated', 'state': resumed})
            # A complete new candidate replaces the hotseat owner. Its map must
            # be rebound after disposing the outgoing view's shared renderer.
            click('new-game'); wait(lambda s: s.get('kind') == 'new-game-setup')
            enter('directory', str(args.content.resolve())); enter('seed', '99')
            click('start'); choose('size', 0); choose('difficulty', 2)
            choose('opponents', 4); choose('barbarians', 0); choose('rules', 0); choose('gender', 0)
            choose('tribe', 0); question('names'); enter('leader', 'Seat Solo'); click('accept'); choose('style', 0)
            question('introduction'); click('accept')
            solo = wait(lambda s: s.get('kind') == 'generated-single-player' and (s.get('play') or {}).get('CanAct') and s.get('mapDrawn'))
            assert solo['play']['Ruler'] == 'Seat Solo' and not solo['cities']['Records']
            assert 'Hidden One' not in json.dumps(solo)
            subprocess.run(['import', '-window', str(window), str(args.output) + '.replacement.png'], check=True, timeout=10)
            checks.append({'name': 'single-player-replacement-rendered', 'state': solo})
            build = json.loads(Path(str(observation) + '.identity.json').read_text()); compiled = validate(build)
            assert all(secret not in json.dumps(checks) for secret in secrets.values())
            driver.close_window(window); assert process.wait(timeout=10) == 0
            for path, digest in {**content, **artifacts}.items(): assert identity.sha(Path(path)) == digest, path
            args.output.write_text(json.dumps({'format': 'openciv2-hotseat-desktop/1', 'passed': True, 'checks': checks,
                'identity': build, 'compiledSources': compiled, 'contentInputs': content,
                'authoredLoadInputs': authored,
                'command': command, 'invokedArtifacts': artifacts}, indent=2) + '\n')
            print(f'{len(checks)} graphical hotseat checks passed.')
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
