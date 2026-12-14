#!/usr/bin/env python3
"""Drive the real F05 desktop wizard, cancel/retry and replace a generated game.

Run only on an isolated Xvfb display. Selected installation inputs are text data;
these are implementation integration checks, not original-game observations.
"""
import argparse
from contextlib import contextmanager
import shutil
import json
from pathlib import Path
import subprocess
import struct
import tempfile
import time

from run_application_native import X11
from run_application import validate
import write_identity as identity
from rule_inputs import snapshot_bundle, continuation_identity, fresh_game_state


@contextmanager
def setup_directory(args):
    if not args.record_replay:
        with tempfile.TemporaryDirectory(prefix='oc2-setup-input-') as directory:
            yield directory
        return

    # Capsules retain startup and storage paths. Recreate the same empty
    # workspace for both runs without reusing any previous setup files.
    baseline = args.focus_compare or args.output
    root = baseline.resolve().with_name(baseline.name + '.workspace')
    root.mkdir(mode=0o700)
    try:
        yield root
    finally:
        shutil.rmtree(root)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--content', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--gameplay', type=Path, help='Explicit rules selected through the setup controls')
    parser.add_argument('--map', type=Path, help='Authored classic raw map with a retained seed and tribe hints')
    parser.add_argument('--acceleration', type=int, choices=[0, 1, 2], default=0)
    parser.add_argument('--record-replacements', action='store_true', help='Include cancelled, failed, fresh and classic replacement attempts in the recording')
    parser.add_argument('--focus-compare', type=Path,
                        help='Repeat a seeded --record-replay run with focus changes and resize. Supply the first output JSON path.')
    parser.add_argument('--record-replay', action='store_true', help='Record initial wizard setup and replay its saved game')
    parser.add_argument('--new-starts', action='store_true', help='Use fresh starting locations on a premade map')
    parser.add_argument('--new-map-pattern', action='store_true', help='Generate a new premade resource pattern using a captured clock input')
    parser.add_argument('--random', action='store_true', help='Use random world parameters through the graphical wizard')
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    parser.add_argument('--lua-human', action='store_true', help='Use the optional launcher for manual play with pure rule hooks')
    parser.add_argument('--review-width', type=int, choices=(800, 1200))
    parser.add_argument('--assets', type=Path)
    parser.add_argument('--fonts', type=Path)
    args = parser.parse_args()
    if args.review_width and (not args.assets or not args.fonts or args.gameplay or args.record_replay):
        parser.error('--review-width needs --assets and --fonts and the ordinary classic game')
    if args.focus_compare and (not args.record_replay or args.record_replacements or args.map or args.gameplay
                               or args.output.resolve() == args.focus_compare.resolve()):
        parser.error('--focus-compare requires a second generated --record-replay run with a different output')
    if args.lua_human and args.record_replay: parser.error('--lua-human and --record-replay are separate launcher modes')
    if args.record_replacements and not args.record_replay: parser.error('--record-replacements requires --record-replay')
    if args.random and args.map: parser.error('--random and --map are separate setup modes')
    if args.new_starts and not args.map: parser.error('--new-starts requires --map')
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
    with setup_directory(args) as directory, open(str(args.output) + '.log', 'w') as log:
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
        if args.review_width:
            command += ['--assets', str(args.assets), '--fonts', str(args.fonts)]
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
                if target := driver.window_for(process.pid):
                    subprocess.run(['import', '-window', str(target), str(args.output) + '.failure.png'], timeout=10)
                raise RuntimeError('Setup desktop timeout: ' + json.dumps(read()))

            wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned desktop window')
            driver.wait_placement(window)

            if args.review_width:
                height = 600 if args.review_width == 800 else 850
                driver.x.XResizeWindow(driver.display, window, args.review_width, height)
                driver.x.XFlush(driver.display)
                time.sleep(.4)

            def capture(name):
                if not args.review_width: return
                path = Path(str(args.output) + '.' + name + '.png')
                time.sleep(.45)
                subprocess.run(['import', '-window', str(window), str(path)], check=True, timeout=10)
                assert subprocess.check_output(['identify', '-format', '%wx%h', str(path)]).decode() == f'{args.review_width}x{height}'
                checks.append({'name': name, 'capture': identity.sha(path)})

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

            def enter(name, value, advanced=True):
                if advanced and name in ('directory', 'seed', 'load-path', 'gameplay-path'): driver.advanced_setup(wait, click)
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
                    if args.review_width:
                        click('home')
                        click('map')
                        enter('load-path', str(selected_map), advanced=False)
                        click('browse-save')
                        wait(lambda s: s.get('picking'))
                        time.sleep(.5)
                        driver.key('Escape')
                        wait(lambda s: not s.get('picking') and 'premade' in s['controls'])
                        capture('map-picked')
                    else:
                        enter('load-path', str(selected_map))
                    click('premade')
                    question('map-pattern')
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

            rivals = {}

            def change_focus(question_id, width):
                expected = question(question_id)['prompt']
                height = 600 if width == 800 else 850
                driver.x.XResizeWindow(driver.display, window, width, height)
                driver.x.XFlush(driver.display)
                time.sleep(.4)
                driver.key('Tab')
                driver.chord('Shift_L', 'Tab')
                time.sleep(.3)
                assert question(question_id)['prompt'] == expected
                path = Path(str(args.output) + '.' + question_id + '.png')
                subprocess.run(['import', '-window', str(window), str(path)], check=True, timeout=10)
                assert struct.unpack('>II', path.read_bytes()[16:24]) == (width, height)
                checks.append(dict(name='resize-' + question_id, width=width, capture=identity.sha(path)))

            def wizard(exercise_back=False):
                if args.focus_compare:
                    change_focus('size', 800)
                rivals.clear()
                if args.map:
                    if args.review_width:
                        header = struct.unpack_from('<7H', args.map.read_bytes())
                        hints = struct.unpack_from('<21h', args.map.read_bytes(), 14)
                        for label in (args.map.name, f'{header[0]//2} × {header[1]}', 'Flat' if flat else 'Wraps east–west',
                                      f'Resource pattern {header[4]}', f'{sum(x >= 0 for x in hints)} start hints'):
                            assert label in question('map-pattern')['prompt']['Description']
                        capture('pattern')
                    choose('map-pattern', 0 if args.new_map_pattern else 1)
                    question('map-starts')
                    capture('locations')
                    choose('map-starts', 0 if args.new_starts else 1)
                    if args.review_width:
                        summary = question('difficulty')['prompt']['Description']
                        assert ('New starts' if args.new_starts else 'Keep starts') in summary
                        assert ('New resources' if args.new_map_pattern else 'Keep resources') in summary
                        capture('map-summary')
                    if exercise_back: checks.append({'name': 'premade-pattern-and-starts', 'map': map_input})
                else:
                    choose('size', 3); question('custom-size')
                    if exercise_back:
                        enter('width', '19'); enter('height', '20'); click('accept')
                        state = question('custom-size')
                        assert {row['Id']: row['Value'] for row in state['prompt']['Fields']} == {'width': '50', 'height': '80'}
                        click('back'); question('size'); choose('size', 3); question('custom-size')
                        checks.append({'name': 'custom-size-invalid-and-back', 'state': read()})
                    enter('width', '45' if args.review_width else '25')
                    enter('height', '60' if args.review_width else '41')
                    click('accept')
                    if not args.random:
                        for parameter in ('LandMass', 'LandForm', 'Climate', 'Temperature', 'Age'):
                            choose('parameter.' + parameter, 1)
                choose('difficulty', 2); question('opponents')
                if exercise_back:
                    click('back'); state = question('difficulty'); assert state['prompt']['Selected'] == 2
                    click('accept'); question('opponents')
                    checks.append({'name': 'player-back-retains-difficulty', 'state': read()})
                if args.review_width:
                    capture('opponent-count')
                    choose('opponents', 5)
                    choose('barbarians', 4)
                    question('rules')
                    capture('random-rules')
                    choose('rules', 0)
                    question('gender')
                    click('back')
                    question('difficulty')
                    click('accept')
                choose('opponents', 0 if args.review_width else 4)
                choose('barbarians', 0)
                choose('rules', 1)
                state = question('advanced')
                if args.map:
                    assert next(row['Value'] for row in state['prompt']['Checks'] if row['Id'] == 'flat') == flat
                for name, value in [('simplified', False), ('flat', flat), ('opponents', True),
                                    ('accelerated', args.acceleration > 0), ('bloodlust', bool(args.review_width)), ('no-restart', True)]:
                    check(name, value)
                capture('advanced-rules')
                click('accept')
                if args.acceleration > 0:
                    question('acceleration')
                    capture('years')
                    choose('acceleration', args.acceleration)
                if args.review_width:
                    choose('gender', 1)
                    choose('tribe', 1)
                    question('names')
                    enter('leader', 'Discard')
                    click('back')
                    question('gender')
                choose('gender', 0); option('tribe', 4); check('custom', True); click('accept')
                question('names'); enter('leader', 'Native Leader'); enter('plural', 'Native People'); enter('adjective', 'Native')
                capture('names')
                click('action.1'); state = question('titles')
                capture('titles')
                chosen_titles = {int(row['Id']): row['Value'] for row in state['prompt']['Fields']}
                chosen_titles[1] = 'Guide'; enter('1', 'Guide'); click('accept')
                state = question('names'); assert state['prompt']['Fields'][0]['Value'] == 'Native Leader'
                if exercise_back:
                    click('action.1'); state = question('titles'); assert state['prompt']['Fields'][1]['Value'] == 'Guide'
                    enter('1', 'Discarded'); click('back'); question('names'); click('action.1')
                    state = question('titles'); assert state['prompt']['Fields'][1]['Value'] == 'Guide'; click('back'); question('names')
                    checks.append({'name': 'custom-name-and-title-cancellation', 'state': read()})
                click('accept')
                if args.review_width:
                    choose('style', 1)
                    first_slot = wait(lambda s: (s.get('prompt') or {}).get('Id', '').startswith('opponent.'))['prompt']
                    choose(first_slot['Id'], first_slot['Options'][1]['Id'])
                    wait(lambda s: (s.get('prompt') or {}).get('Id', '').startswith('opponent.') and s['prompt']['Id'] != first_slot['Id'])
                    click('back')
                    question('style')
                    capture('style-revisit')
                choose('style', 2)
                excluded = {4}
                for _ in range(6 if args.review_width else 2):
                    state = wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'].startswith('opponent.')
                                 and int(s['prompt']['Id'].split('.')[1]) not in rivals)
                    prompt = state['prompt']
                    slot = int(prompt['Id'].split('.')[1])
                    if args.review_width:
                        assert str(slot) in prompt['Title']
                        assert prompt['Options'][0]['Id'] == -2
                        allowed = {row['Id'] for row in prompt['Options'][1:]}
                        assert len(allowed) == 3 and allowed.isdisjoint(excluded)
                        excluded.update(allowed)
                        capture(prompt['Id'])
                    tribe = prompt['Options'][2 if args.review_width else 1]['Id']
                    if args.review_width and prompt['Id'] == first_slot['Id']:
                        earlier = first_slot['Options'][1]
                        assert earlier['Label'] in prompt['Description']
                        rivals[slot] = earlier['Id']
                        choose(prompt['Id'], -2)  # F05 Random leaves the pending override intact.
                    else:
                        rivals[slot] = tribe
                        choose(prompt['Id'], tribe)
                if args.focus_compare:
                    change_focus('introduction', 1200)
                state = question('introduction')
                assert state['prompt']['Title'] == 'Native Leader of the Native People'
                if args.review_width:
                    assert state['prompt']['CityStyle'] == 2 and state['prompt']['Description']
                    capture('introduction-ready')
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
                    # The new question can arrive before its first layout. Require
                    # stable hit bounds belonging to this command and interaction.
                    def active(s):
                        command = s.get('command') or {}
                        return (command.get('Correlation') == state['command']['Correlation'] and
                                (command.get('Interaction') or {}).get('Id') == interaction['Id'])
                    capture('arrival-' + str(len(replies)))
                    previous = None
                    stable_since = time.monotonic()
                    def ready(s):
                        nonlocal previous, stable_since
                        box = (s.get('choices') or {}).get(str(choice))
                        if previous != box:
                            previous = box
                            stable_since = time.monotonic()
                        return active(s) and box and box['enabled'] and box['height'] > 0 and time.monotonic() - stable_since >= .2
                    box = wait(ready)['choices'][str(choice)]
                    replies.append({'prompt': spec['Prompt'], 'choice': choice})
                    driver.click(window, box)
                    wait(lambda s: not active(s))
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
            capture('entered')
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
            if args.review_width:
                # F06 GameState, CivNames, Civ blocks. Verify admitted choices after world generation.
                def word(offset):
                    return int.from_bytes(initial[offset:offset+2], 'little', signed=True)
                player = initial[12 + 0x1b]
                names = 12 + 0x14a
                civs = names + 8 * 0xf2
                assert word(names + player * 0xf2) == 2
                assert initial[names + player * 0xf2 + 2:][:14] == b'Native Leader\0'
                assert initial[names + player * 0xf2 + 0x4a + 24:][:6] == b'Guide\0'
                assert word(civs + player * 0x594 + 6) == 4
                assert set(rivals) == set(range(1, 8)) - {player}
                assert {slot: word(civs + slot * 0x594 + 6) for slot in rivals} == rivals
                assert initial[12 + 0x20:12 + 0x22] == bytes([2, 0])
                assert word(12) & 0x8180 == (0x8180 if flat else 0x180)
                assert first['overview']['Flat'] == flat
                assert not first['menu']['single-player.menu/classic.WORLD/606'][-1]['enabled']
                if args.map:
                    raw = args.map.read_bytes()
                    width, height, area, topology, seed = struct.unpack_from('<5H', raw)
                    offset = civs + 8 * 0x594
                    saved = struct.unpack_from('<5H', initial, offset)
                    assert saved[:4] == (width, height, area, topology)
                    assert (saved[4] != seed) == args.new_map_pattern
                    terrain = offset + 14 + area * 7
                    # W02 can update resource suppression (0x40) with a new pattern.
                    # Compare every terrain and river, retaining all other high bits.
                    original = raw[98:98+6*area:6]
                    tiles = initial[terrain:terrain+6*area:6]
                    assert len(original) == len(tiles) == area
                    assert all((a ^ b) in (0, 0x40) for a, b in zip(original, tiles))
                    if not args.new_map_pattern: assert original == tiles
                    start = first['play']['Units'][0]['Unit']['Position']
                    hint = (struct.unpack_from('<h', raw, 14+2*4)[0], struct.unpack_from('<h', raw, 56+2*4)[0])
                    if not args.new_starts: assert (start['X'], start['Y']) == hint
                    checks.append({'name': 'map-result', 'start': start, 'hint': hint,
                                   'newStarts': args.new_starts, 'savedSeed': saved[4], 'mapSeed': seed, 'tiles': area})
                checks.append({'name': 'verified-slots', 'rivals': rivals, 'player': player, 'rules': word(12) & 65535})
            elif not args.record_replay or args.record_replacements:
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
                if args.focus_compare:
                    # A matching capsule includes the setup answers and every
                    # gameplay and presentation random boundary, even after
                    # interaction decisions. Compare the save separately.
                    reference = json.loads(args.focus_compare.read_bytes())
                    baseline = next(c for c in reference['checks'] if c['name'] == 'setup-input-replay-save-equality')
                    assert baseline['saveSha256'] == identity.sha(replayed)
                    assert baseline['capsuleSha256'] == identity.sha(retained)
                    checks.append(dict(name='focus-invariant', baseline=identity.sha(args.focus_compare)))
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
