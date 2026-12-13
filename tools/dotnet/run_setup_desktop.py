#!/usr/bin/env python3
"""Drive the real F05 desktop wizard, cancel/retry and replace a generated game.

Run only on an isolated Xvfb display. Selected installation inputs are text data;
these are implementation integration checks, not original-game observations.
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
from rule_inputs import snapshot_bundle, continuation_identity, fresh_game_state


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--content', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--gameplay', type=Path, help='Explicit rules selected through the setup controls')
    parser.add_argument('--map', type=Path, help='Authored classic raw map with a retained seed and tribe hints')
    parser.add_argument('--acceleration', type=int, choices=[0, 1, 2], default=0)
    parser.add_argument('--record-replacements', action='store_true', help='Include cancelled, failed, fresh and classic replacement attempts in the recording')
    parser.add_argument('--record-replay', action='store_true', help='Record initial wizard setup and replay its saved game')
    parser.add_argument('--new-map-pattern', action='store_true', help='Generate a new premade resource pattern using a captured clock input')
    parser.add_argument('--random', action='store_true', help='Use random world parameters through the graphical wizard')
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    parser.add_argument('--lua-human', action='store_true', help='Use the optional launcher for manual play with pure rule hooks')
    args = parser.parse_args()
    if args.lua_human and args.record_replay: parser.error('--lua-human and --record-replay are separate launcher modes')
    if args.record_replacements and not args.record_replay: parser.error('--record-replacements requires --record-replay')
    if args.random and args.map: parser.error('--random and --map are separate setup modes')
    if args.new_map_pattern and not args.map: parser.error('--new-map-pattern requires --map')
    args.output.parent.mkdir(parents=True, exist_ok=True)
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    content = {str(p.resolve()): identity.sha(p) for p in args.content.iterdir() if p.is_file() and p.name.lower() in leaves}
    artifacts = {str(p.resolve()): identity.sha(p) for p in Path(args.adapter[-1]).resolve().parent.rglob('*') if p.is_file() and p.suffix != '.pdb'}
    reporting = {str(p.relative_to(identity.ROOT)): identity.sha(p) for p in (identity.ROOT / 'tools/dotnet').glob('*.py')}
    map_input = {str(args.map.resolve()): identity.sha(args.map)} if args.map else {}
    # F06 raw-map header: topology is the unsigned word at offset 6.
    flat = int.from_bytes(args.map.read_bytes()[6:8], 'little') != 0 if args.map else True
    checks = []
    with tempfile.TemporaryDirectory(prefix='oc2-setup-input-') as directory, open(str(args.output) + '.log', 'w') as log:
        root = Path(directory); observation = root / 'state.json'
        capsule = root / 'setup.oc2replay'
        selected_rules, rule_inputs = snapshot_bundle(args.gameplay, root / 'rules') if args.gameplay else (None, {})
        content_directory = args.content.resolve(); selected_map = args.map.resolve() if args.map else None
        if args.record_replay:
            content_directory = root / 'content'; content_directory.mkdir()
            for source in args.content.iterdir():
                if source.is_file() and source.name.lower() in leaves:
                    (content_directory / source.name).write_bytes(source.read_bytes())
            if args.map:
                selected_map = root / 'selected.MP'; selected_map.write_bytes(args.map.read_bytes())
        recording = ['--script', str(identity.ROOT / 'examples/automation/next-production.lua'), '--record', str(capsule), '--game', 'new'] if args.record_replay else []
        command = [*args.adapter, *(['--human'] if args.lua_human else []), *recording, '--observe', str(observation), '--storage-directory', str(root / 'storage'),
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
                from PIL import ImageGrab
                ImageGrab.grab(xdisplay=__import__('os').environ['DISPLAY']).save(str(args.output) + '.failure.png')
                Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
                raise RuntimeError('Setup desktop timeout: ' + json.dumps(read()))

            wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned desktop window')
            driver.wait_placement(window)

            def click(name):
                if driver.play_surface(window, read, wait, name): return
                previous = None; stable_since = time.monotonic()
                def settled(state):
                    nonlocal previous, stable_since
                    box = state.get('controls', {}).get(name)
                    if box != previous:
                        previous = box; stable_since = time.monotonic()
                    return box and box.get('enabled') and box['height'] > 0 and time.monotonic() - stable_since >= .12
                state = wait(settled)
                driver.click(window, state['controls'][name])

            def enter(name, value):
                if name in ('directory', 'seed', 'load-path', 'gameplay-path'): driver.advanced_setup(wait, click)
                click(name); driver.chord('Control_L', 'a')
                for char in value:
                    if char == '_': driver.chord('Shift_L', 'minus')
                    elif char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))

            def question(name):
                return wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'] == name
                            and (s.get('controls', {}).get('accept') or {}).get('height', 0) > 0)

            def option(name, value):
                state = question(name)
                index = next(i for i, row in enumerate(state['prompt']['Options']) if row['Id'] == value)
                driver.select_setup_option(click, state['prompt'], index)

            def choose(name, value):
                option(name, value); click('accept')

            def check(name, value):
                state = read(); current = next(row['Value'] for row in state['prompt']['Checks'] if row['Id'] == name)
                if current != value: click(name)

            def start(custom=True, use_rules=True):
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy'))
                enter('directory', str(content_directory)); enter('seed', '99')
                if selected_rules: enter('gameplay-path', str(selected_rules) if use_rules else ' ')
                # Each launcher instance begins with Customize unchecked; subsequent cancelled attempts preserve it.
                if args.map:
                    enter('load-path', str(selected_map)); click('premade'); question('map-pattern')
                else:
                    if custom and not args.random: click('customize')
                    click('start'); question('size')

            # Failed content admission returns to the same screen without a game.
            enter('directory', str(root / 'missing')); click('start')
            wait(lambda s: not s.get('busy') and 'Could not start' in s.get('message', ''))
            checks.append({'name': 'failed-content-retry', 'state': read()})
            if selected_rules:
                enter('directory', str(content_directory)); enter('gameplay-path', str(root / 'missing.json')); click('start')
                wait(lambda s: not s.get('busy') and 'Could not start' in s.get('message', ''))
                checks.append({'name': 'failed-rule-selection-retry', 'state': read()})

            def wizard(exercise_back=False):
                if args.map:
                    choose('map-pattern', 0 if args.new_map_pattern else 1); choose('map-starts', 1)
                    if exercise_back: checks.append({'name': 'premade-pattern-and-starts', 'map': map_input})
                else:
                    choose('size', 3); question('custom-size')
                    if exercise_back:
                        enter('width', '19'); enter('height', '20'); click('accept')
                        state = question('custom-size')
                        assert {row['Id']: row['Value'] for row in state['prompt']['Fields']} == {'width': '50', 'height': '80'}
                        click('back'); question('size'); choose('size', 3); question('custom-size')
                        checks.append({'name': 'custom-size-invalid-and-back', 'state': read()})
                    enter('width', '25'); enter('height', '41'); click('accept')
                    if not args.random:
                        for parameter in ('LandMass', 'LandForm', 'Climate', 'Temperature', 'Age'):
                            choose('parameter.' + parameter, 1)
                choose('difficulty', 2); question('opponents')
                if exercise_back:
                    click('back'); state = question('difficulty'); assert state['prompt']['Selected'] == 2
                    click('accept'); question('opponents')
                    checks.append({'name': 'player-back-retains-difficulty', 'state': read()})
                choose('opponents', 4); choose('barbarians', 0); choose('rules', 1)
                state = question('advanced')
                if args.map:
                    assert next(row['Value'] for row in state['prompt']['Checks'] if row['Id'] == 'flat') == flat
                for name, value in [('simplified', False), ('flat', flat), ('opponents', True),
                                    ('accelerated', args.acceleration > 0), ('bloodlust', False), ('no-restart', True)]:
                    check(name, value)
                click('accept')
                if args.acceleration > 0: choose('acceleration', args.acceleration)
                choose('gender', 0); option('tribe', 4); check('custom', True); click('accept')
                question('names'); enter('leader', 'Native Leader'); enter('plural', 'Native People'); enter('adjective', 'Native')
                click('action.1'); state = question('titles')
                chosen_titles = {int(row['Id']): row['Value'] for row in state['prompt']['Fields']}
                chosen_titles[1] = 'Guide'; enter('1', 'Guide'); click('accept')
                state = question('names'); assert state['prompt']['Fields'][0]['Value'] == 'Native Leader'
                if exercise_back:
                    click('action.1'); state = question('titles'); assert state['prompt']['Fields'][1]['Value'] == 'Guide'
                    enter('1', 'Discarded'); click('back'); question('names'); click('action.1')
                    state = question('titles'); assert state['prompt']['Fields'][1]['Value'] == 'Guide'; click('back'); question('names')
                    checks.append({'name': 'custom-name-and-title-cancellation', 'state': read()})
                click('accept'); choose('style', 2)
                for _ in range(2):
                    state = wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'].startswith('opponent.'))
                    name = state['prompt']['Id']; choose(name, state['prompt']['Options'][1]['Id'])
                state = question('introduction')
                assert state['prompt']['Title'] == 'Native Leader of the Native People'
                subprocess.run(['import', '-window', str(window), str(args.output) + '.introduction.png'], check=True, timeout=10)
                click('accept')
                replies = []
                for _ in range(32):
                    state = wait(lambda s: (s.get('play') or {}).get('CanAct') and s.get('mapDrawn')
                                 or ((s.get('command') or {}).get('Interaction') is not None
                                     and bool(s.get('choices'))))
                    if state['play']['CanAct']: break
                    interaction = state['command']['Interaction']; spec = interaction['Spec']
                    choice = spec['DefaultChoice'] if spec['DefaultChoice'] is not None else spec['Choices'][0]
                    box = wait(lambda s: (s.get('choices', {}).get(str(choice)) or {}).get('height', 0) > 0)['choices'][str(choice)]
                    replies.append({'prompt': spec['Prompt'], 'choice': choice})
                    driver.click(window, box)
                    wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != interaction['Id'])
                else: raise RuntimeError('Startup exceeded its interaction budget')
                if replies: checks.append({'name': 'initial-gameplay-decisions', 'replies': replies})
                assert state['play']['Civilization'] == 'Native People' and state['play']['Ruler'] == 'Native Leader'
                assert state['play']['RulerTitle'] == chosen_titles[state['play']['Government']['Id']]
                if args.acceleration > 0: assert len(state['cities']['Records']) > 0
                return state

            if args.record_replay:
                start(); click('cancel-setup')
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy'))
                checks.append({'name': 'cancelled-initial-setup-retry', 'state': read()})
                start(False)
            else: start()
            first = wizard(True)
            if args.lua_human:
                assert first['automation'] is None
                checks.append({'name': 'manual-play-without-player-script'})
            if selected_rules:
                requested = json.loads(selected_rules.read_bytes())
                assert first['rules']['id'] == requested['id'] and first['rules']['custom'] == (requested['mode'] == 'custom')
            extension = '.oc2save' if first['rules']['custom'] else '.SAV'
            checks.append({'name': 'custom-generated-entry', 'state': first})
            subprocess.run(['import', '-window', str(window), str(args.output) + '.game.png'], check=True, timeout=10)
            click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
            save = root / 'storage' / ('Single-Generated.oc2save' if first['rules']['custom'] else 'Generated.SAV'); initial = save.read_bytes()
            if first['rules']['custom']:
                rule_identity = continuation_identity(initial)
                assert rule_identity['BehaviorSha256'] == first['rules']['behavior']
                if selected_rules and json.loads(selected_rules.read_bytes()).get('hooks'):
                    assert rule_identity['Format'] == 'openciv2-game-rules/2' and rule_identity['HookProviderSha256']
            Path(str(args.output) + extension).write_bytes(initial)
            expected_final = initial
            if not args.record_replay or args.record_replacements:
                old_identity = first['play']['Observation']['Runtime']
                if selected_rules:
                    click('new-game')
                    enter('directory', str(content_directory)); enter('gameplay-path', str(root / 'missing-gameplay.json'))
                    click('start'); wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy') and s.get('message'))
                    click('return'); resumed = wait(lambda s: (s.get('play') or {}).get('CanAct'))
                    assert resumed['play']['Observation']['Runtime'] == old_identity and resumed['rules'] == first['rules']
                    click('save'); wait(lambda s: s.get('message', '').startswith('Saved to ')); assert save.read_bytes() == initial
                    checks.append({'name': 'failed-rule-candidate-preserves-game', 'state': resumed})
                click('new-game'); start(False); click('cancel-setup')
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy'))
                click('return'); resumed = wait(lambda s: (s.get('play') or {}).get('CanAct'))
                assert resumed['play']['Observation']['Runtime'] == old_identity
                click('save'); wait(lambda s: s.get('message', '').startswith('Saved to ')); assert save.read_bytes() == initial
                checks.append({'name': 'cancelled-candidate-preserves-game', 'state': resumed})
                click('new-game'); start(); second = wizard()
                assert second['play']['Observation']['Runtime'] != old_identity
                click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                if fresh_game_state(save.read_bytes()) != fresh_game_state(initial):
                    Path(str(args.output) + '.fresh-initial.oc2save').write_bytes(initial)
                    Path(str(args.output) + '.fresh-next.oc2save').write_bytes(save.read_bytes())
                assert fresh_game_state(save.read_bytes()) == fresh_game_state(initial), 'Fresh setup after another game changed world/RNG/content/view state'
                checks.append({'name': 'fresh-replacement-exact-state' if initial.startswith(b'OC2DSP01') else 'fresh-replacement-exact-save',
                               'sha256': identity.sha(save), 'state': second})
                if initial.startswith(b'OC2DSP01'):
                    native_image = save.read_bytes()
                    hidden_rules = root / 'removed-rules'
                    selected_rules.parent.rename(hidden_rules)
                    try:
                        click('new-game'); enter('directory', str(root / 'missing-content')); enter('seed', 'invalid')
                        enter('gameplay-path', ' '); enter('load-path', str(save)); click('load')
                        restored = wait(lambda s: (s.get('play') or {}).get('CanAct') and s.get('mapDrawn'))
                        assert restored['rules'] == second['rules']
                        for field in ('Turn', 'Year', 'Gold', 'Civilization', 'Ruler', 'Research', 'Rates', 'Government'):
                            assert restored['play'][field] == second['play'][field]
                        click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                        assert (root / 'storage' / 'Single-Loaded.oc2save').read_bytes() == native_image
                        checks.append({'name': 'custom-native-archive-only-load-and-exact-resave', 'state': restored})
                    finally:
                        hidden_rules.rename(selected_rules.parent)
                if selected_rules:
                    click('new-game'); start(use_rules=False); classic = wizard()
                    assert not classic['rules']['custom'] and classic['rules']['id'] == 'classic-mge-5.4.0f'
                    checks.append({'name': 'fresh-default-after-custom', 'state': classic})
                    if args.record_replay:
                        click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                        extension = '.SAV'
                        expected_final = (root / 'storage' / 'Generated.SAV').read_bytes()
                        Path(str(args.output) + extension).write_bytes(expected_final)
            build = json.loads(Path(str(observation) + '.identity.json').read_text()); compiled = validate(build, desktop_automation=args.record_replay or args.lua_human)
            driver.close_window(window)
            assert process.wait(timeout=10) == 0
            checks.append({'name': 'native-close', 'exitCode': 0})
            if args.record_replay:
                retained = Path(str(args.output) + '.oc2replay'); retained.write_bytes(capsule.read_bytes())
                (root / 'storage').rename(root / 'original-storage')
                content_directory.rename(root / 'original-content')
                if selected_map: selected_map.rename(root / 'original-map.MP')
                if selected_rules: selected_rules.parent.rename(root / 'original-rules')
                replayed = root / ('replayed' + extension)
                subprocess.run([*args.adapter, '--replay', str(retained), '--output', str(replayed)], check=True, stdout=log, stderr=subprocess.STDOUT, timeout=120)
                assert replayed.read_bytes() == expected_final, 'Setup replay differs from native saved game'
                assert not (root / 'storage').exists() and not content_directory.exists() and (not selected_map or not selected_map.exists())
                assert not selected_rules or not selected_rules.exists()
                checks.append({'name': 'setup-input-replay-save-equality', 'capsuleSha256': identity.sha(retained), 'saveSha256': identity.sha(replayed)})
            if any(identity.sha(Path(path)) != digest for path, digest in {**artifacts, **content, **map_input, **rule_inputs}.items()) or any(
                    identity.sha(identity.ROOT / path) != digest for path, digest in reporting.items()):
                raise RuntimeError('Inputs changed during native run')
            args.output.write_text(json.dumps({'format': 'openciv2-setup-desktop/1', 'acceleration': args.acceleration, 'newMapPattern': args.new_map_pattern, 'randomParameters': args.random,
                'checks': checks, 'identity': build, 'compiledSources': compiled, 'contentInputs': content, 'mapInputs': map_input, 'ruleInputs': rule_inputs,
                'command': command, 'reportingSources': reporting, 'invokedArtifacts': artifacts}, indent=2) + '\n')
            print(f'{len(checks)} graphical setup checks passed (acceleration {args.acceleration}).')
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
