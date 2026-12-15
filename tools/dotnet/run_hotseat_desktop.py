#!/usr/bin/env python3
"""Drive desktop N04 setup, handoffs, passwords, classic HOT load and S01 entry.

Run on an isolated virtual display. Classic installation inputs are text data;
this is an implementation regression, not original-game interchange evidence.
"""
import argparse
import hashlib
import json
import shutil
from pathlib import Path
import subprocess
import struct
import tempfile
import time

from run_application_native import X11
from run_application import validate
from rule_inputs import create_pilot
from hotseat_scenario_inputs import create_package
from hotseat_scenario_task_inputs import task_source, player_source, turn_event_task_source
from hotseat_rule_inputs import configure_rules, rule_task_source, checkpoint_parts, timer_replay_summary
import write_identity as identity
from desktop_resources import check_resources


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--content', type=Path, required=True)
    parser.add_argument('--roster', choices=['join','capacity','premade'])
    parser.add_argument('--wrong-mode-save', type=Path)
    parser.add_argument('--world-map', type=Path)
    parser.add_argument('--city-review', action='store_true')
    parser.add_argument('--review-width', type=int, choices=[800, 1200])
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--probe', type=Path, default=identity.ROOT / 'tests/OpenCiv2.FoundationProbe/bin/Release/net11.0/OpenCiv2.FoundationProbe.dll')
    parser.add_argument('--native-save', action='store_true', help='Qualify native save/load after removing source content')
    parser.add_argument('--custom-scenario', choices=['data', 'hooks'], help='Select authored custom rules for Classic scenario entry and native continuation')
    parser.add_argument('--native-scenario', action='store_true', help='Start the authored native package and qualify its archive/autosaves')
    parser.add_argument('--scenario-scripts', action='store_true', help='Exercise enabled scenario steps and complete private task saves')
    parser.add_argument('--scenario-rules', choices=['keep', 'revoke'], help='Join terrain/building/naval rules to the private Lua branch and cold load')
    parser.add_argument('--replay-resume', action='store_true', help='Record the cold resumed rule or joint-task scenario and replay accepted owners without the Lua producer')
    parser.add_argument('--timed-replay', action='store_true', help='Keep the two-minute human timer enabled through private cold loads, expiry and replay')
    parser.add_argument('--joint-tasks', action='store_true', help='Also suspend, save and independently resume a per-seat player step task')
    parser.add_argument('--turn-event', choices=['initial', 'next-round'], help='Save a live native turn-event prompt, restore privately and finish it once')
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    args = parser.parse_args()
    if args.city_review and (not args.review_width or args.roster or args.custom_scenario or args.native_save):
        parser.error('--city-review needs the ordinary two-player review layout')
    if args.roster and (not args.review_width or args.custom_scenario or args.native_save):
        parser.error('--roster requires --review-width and the classic setup profile')
    if bool(args.roster) != bool(args.wrong_mode_save):
        parser.error('--wrong-mode-save requires a single-player native fixture for each --roster run')
    if (args.roster == 'premade') != bool(args.world_map): parser.error('--world-map is required only with --roster premade')
    if args.native_scenario and (not args.custom_scenario or not args.native_save):
        parser.error('--native-scenario requires --custom-scenario and --native-save')
    if args.scenario_scripts and not args.native_scenario:
        parser.error('--scenario-scripts requires --native-scenario')
    if args.joint_tasks and not args.scenario_scripts:
        parser.error('--joint-tasks requires --scenario-scripts')
    if args.scenario_rules and (not args.scenario_scripts or args.custom_scenario != 'data' or args.joint_tasks or args.turn_event):
        parser.error('--scenario-rules requires --scenario-scripts --custom-scenario data without joint tasks or turn events')
    if args.replay_resume and not (args.scenario_rules or args.joint_tasks):
        parser.error('--replay-resume requires --scenario-rules or --joint-tasks')
    if args.timed_replay and not args.replay_resume:
        parser.error('--timed-replay requires --replay-resume')
    if args.turn_event and (not args.native_scenario or args.joint_tasks):
        parser.error('--turn-event requires --native-scenario without --joint-tasks')
    args.output.parent.mkdir(parents=True, exist_ok=True)
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    if args.city_review:
        leaves.update({"describe.txt", "pedia.txt", "menu.txt","units.gif","terrain1.gif","terrain2.gif","icons.gif","improve.gif"})
    content = {str(p.resolve()): identity.sha(p) for p in args.content.iterdir() if p.is_file() and p.name.lower() in leaves}
    entrypoint = next(Path(arg).resolve() for arg in args.adapter if arg.endswith('.dll') and Path(arg).is_file())
    artifacts = {str(p.resolve()): identity.sha(p) for parent in [entrypoint.parent, args.probe.resolve().parent]
                 for p in parent.rglob('*') if p.is_file() and p.suffix != '.pdb'}
    reporting = {str(p): identity.sha(p) for p in [Path(__file__).resolve(),
        *[identity.ROOT / 'tools/dotnet' / name for name in ('rule_inputs.py', 'hotseat_scenario_inputs.py', 'hotseat_scenario_task_inputs.py', 'hotseat_rule_inputs.py', 'run_application_native.py',
          'run_application.py', 'write_identity.py', 'desktop_resources.py', 'run_xwayland_virtual.py')]]}
    checks = []
    with tempfile.TemporaryDirectory(prefix='oc2-hotseat-') as directory, open(str(args.output) + '.log', 'w') as log:
        root = Path(directory); observation = root / 'state.json'; storage = root / 'storage'
        data = root / 'content'; data.mkdir()
        def copy_content():
            data.mkdir(exist_ok=True)
            for path in content: shutil.copy2(path, data / Path(path).name)
        copy_content()
        rules = create_pilot(root / 'rules', terrain=True, hooks=args.custom_scenario == 'hooks') if args.custom_scenario else None
        if args.scenario_rules: configure_rules(rules)
        rule_sources = {str(p.relative_to(rules.parent)): p.read_text() for p in rules.parent.rglob('*') if p.is_file()} if rules else None
        player_script = root / 'seat.lua'
        if args.joint_tasks: player_script.write_text(player_source())
        script_options = ['--human'] if (args.custom_scenario == 'hooks' or args.scenario_scripts) and '--human' not in args.adapter else []
        command = [*args.adapter, *script_options,
                   '--observe', str(observation), '--storage-directory', str(storage), '--renderer-settings', str(root / 'renderer.json')]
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
                Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
                subprocess.run(['import', '-window', str(window), str(args.output) + '.failure.png'], timeout=10)
                raise RuntimeError('Hotseat UI timeout')

            wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned native window')
            driver.wait_placement(window)

            height = 600 if args.review_width == 800 else 850

            def review_layout():
                if not args.review_width: return
                driver.x.XResizeWindow(driver.display, window, args.review_width, height)
                driver.x.XFlush(driver.display)
                time.sleep(.6)

            review_layout()

            def capture(name):
                if not args.review_width: return
                path = Path(str(args.output) + '.' + name + '.png')
                time.sleep(.35)
                subprocess.run(['import', '-window', str(window), str(path)], check=True, timeout=10)
                assert subprocess.check_output(['identify', '-format', '%wx%h', str(path)]).decode() == f'{args.review_width}x{height}'
                checks.append({'name': name, 'capture': identity.sha(path)})

            def click(name, group='controls'):
                if group == 'controls':
                    # The observed incoming seat precedes the first presented
                    # frame after a private dialog. Do not click through it.
                    if name in (read().get('menu') or {}):
                        time.sleep(.5)
                    if driver.play_surface(window, read, wait, name): return
                last = None; since = time.monotonic()
                def stable(s):
                    nonlocal last, since
                    box = s.get(group, {}).get(name)
                    if box != last: last = box; since = time.monotonic()
                    return box and box['enabled'] and box['height'] > 0 and time.monotonic() - since >= .12
                state = wait(stable)
                driver.click(window, state[group][name])
                if group == 'choices':
                    interaction = state['command']['Interaction']['Id']
                    wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != interaction)

            def type_text(value):
                for char in value:
                    if char == '_': driver.chord('Shift_L', 'minus')
                    elif char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))

            def enter(name, value):
                if name in ('directory', 'seed', 'load-path', 'gameplay-path'): driver.advanced_setup(wait, click)
                click(name); driver.chord('Control_L', 'a')
                if not value: driver.key('BackSpace')
                type_text(value)

            def question(name):
                return wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'] == name
                            and (s.get('controls', {}).get('accept') or {}).get('height', 0) > 0)

            def choose(name, choice):
                state = question(name)
                index = next(i for i, row in enumerate(state['prompt']['Options']) if row['Id'] == choice)
                driver.select_setup_option(click, state['prompt'], index)
                click('accept')

            enter('directory', str(data)); enter('seed', '99')
            capacity = args.roster == 'capacity'
            if args.roster:
                click('home'); click('local')
                if args.world_map:
                    click('hotseat-map')
                    click('load-path'); driver.chord('Control_L', 'a'); type_text(str(args.world_map.resolve()))
                    click('premade')
                    choose('map-pattern', 1); choose('map-starts', 1)
                else:
                    click('hotseat-custom' if capacity else 'hotseat-new')
                    choose('size', 2 if capacity else 0)
                    if capacity:
                        for parameter in ('LandMass', 'LandForm', 'Climate', 'Temperature', 'Age'):
                            choose('parameter.' + parameter, 1)
            else:
                click('hotseat'); click('start')
                question('size'); click('back')
                question('hotseat-world'); capture('world-retry')
                click('cancel-setup')
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'])
                checks.append({'name': 'cancelled-hotseat-candidate'})
                driver.advanced_setup(wait, click)
                click('start'); choose('size', 0)
            choose('difficulty', 2); choose('opponents', 0 if capacity else 4)
            choose('barbarians', 0); choose('rules', 0)
            state = question('hotseat-options')
            assert not state['controls']['chat']['enabled'] and not state['controls']['simultaneous']['enabled']
            if args.roster and not next(c['Value'] for c in state['prompt']['Checks'] if c['Id'] == 'open'):
                click('open')
            # The timed replay route exercises multiple password round trips
            # before its first handoff. Keep the short timer for normal runs.
            setup_limit = 60 if args.timed_replay else 30
            click('accept'); choose('hotseat-timer', 0 if args.roster or args.city_review else setup_limit // 30)
            state = question('hotseat-count')
            counts = sorted(int(row['Label']) for row in state['prompt']['Options'])
            assert counts == list(range(2, 8 if capacity else 4))
            capture('seat-count')
            count = 7 if capacity else 2
            choose('hotseat-count', next(row['Id'] for row in state['prompt']['Options'] if int(row['Label']) == count))
            tribes = []
            for index, word in enumerate(('One', 'Two', 'Three', 'Four', 'Five', 'Six', 'Seven')[:count]):
                choose('gender', 0); state = question('hotseat-tribe')
                assert all(option['Id'] % 7 not in {t % 7 for t in tribes} for option in state['prompt']['Options'])
                if args.roster: capture('tribe-' + word)
                tribe = state['prompt']['Options'][0]['Id']
                tribes.append(tribe)
                choose('hotseat-tribe', tribe); question('names')
                if args.roster and index == 1:
                    enter('leader', 'abcdefghijklmnopqrstuvwx'); click('accept')
                    wait(lambda s: '23 characters' in s.get('message', ''))
                    capture('invalid-roster')
                enter('leader', 'Seat ' + word); click('accept'); choose('style', 0)
            checks.append({'name': 'two-player-roster' if count == 2 else 'full-roster', 'tribes': tribes})
            secrets = {'Seat One': 'SeatSecretOne', 'Seat Two': 'SeatSecretTwo'}
            password_handoff_checked = False
            password_captured = False
            recording_active = False
            replay_credentials = []

            def secret_reply(value, confirmation=None):
                nonlocal password_captured
                if recording_active: replay_credentials.append(value)
                click('password', 'handoffControls'); driver.chord('Control_L', 'a'); type_text(value)
                if 'confirmation' in read()['handoffControls']:
                    click('confirmation', 'handoffControls')
                    type_text(value if confirmation is None else confirmation)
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
                # Authentication can finish before the incoming menu is laid out.
                wait(lambda s: s.get('mapDrawn') and (s.get('play') or {}).get('Ruler') == name
                     and (s.get('commandState', {}).get('password') or {}).get('enabled'))
                capture('before-password-' + name.split()[-1])
                click('password'); password_prompt('new password')
                secret_reply(secrets[name], secrets[name].lower())
                rejected = password_prompt('Passwords do not match')
                assert rejected['play'] is None and rejected['cities'] is None and not rejected['mapDrawn']
                assert secrets[name].lower() not in json.dumps(rejected)
                capture('mismatch-' + name.replace(' ', '-'))
                secret_reply(secrets[name]); password_prompt('Password changed.')
                click('continue', 'handoffControls')
                wait(lambda s: not s.get('handoff') and (s.get('play') or {}).get('CanAct'))
                checks.append({'name': 'password-set-' + name.replace(' ', '-').lower()})

            def playable(name=None, forbidden_prompt=None):
                nonlocal password_handoff_checked
                for _ in range(50):
                    state = wait(lambda s: s.get('kind') == 'hotseat' and
                                 ((s.get('handoff') and ((s.get('handoffControls') or {}).get('continue') or 'ended' in s['handoff']))
                                  or (s.get('play') or {}).get('CanAct') and (name is None or s['play']['Ruler'] == name)
                                  or ((s.get('command') or {}).get('Interaction') and s.get('choices'))))
                    if state.get('handoff'):
                        if state['handoff'].startswith(('Pass the computer', 'Computer turn')):
                            assert state['handoffText'].startswith('Turn ')
                            assert ':  of the' not in state['handoff']
                            wait(lambda s: s.get('handoffFocused'))
                            tag = 'computer-turn' if state['handoff'].startswith('Computer') else 'pass'
                            if not any(c['name'] == tag for c in checks): capture(tag)
                        assert state['play'] is None and state['cities'] is None and state['command'] is None
                        assert state['cursor'] is None and not state['mapDrawn']
                        if 'ended' in state['handoff']: raise RuntimeError(state['handoffText'])
                        old = (state['handoff'], state['handoffText'])
                        if 'password' in (state.get('handoffControls') or {}):
                            seat_name = name or next(seat for seat in secrets if seat in state['handoff'])
                            if not password_handoff_checked:
                                secret_reply(secrets[seat_name].lower())
                                rejected = wait(lambda s: 'Incorrect password' in (s.get('handoffText') or ''))
                                assert rejected['play'] is None and not rejected['mapDrawn']
                                checks.append({'name': 'incorrect-handoff-remains-concealed', 'state': rejected})
                                password_handoff_checked = True
                                old = (rejected['handoff'], rejected['handoffText'])
                            secret_reply(secrets[seat_name])
                        else:
                            click('continue', 'handoffControls')
                        wait(lambda s: (s.get('handoff'), s.get('handoffText')) != old)
                        continue
                    if (state.get('play') or {}).get('CanAct'):
                        if name is not None: assert state['play']['Ruler'] == name, state['play']['Ruler']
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

            def active_cursor(state):
                assert state['play']['ActiveUnit']
                assert state['cursor'] == state['play']['Units'][0]['Unit']['Position'], state['cursor']

            def finish_review():
                build = json.loads(Path(str(observation) + '.identity.json').read_text())
                compiled = validate(build)
                driver.close_window(window); assert process.wait(timeout=10) == 0
                for path,digest in {**content, **artifacts, **reporting}.items(): assert identity.sha(Path(path)) == digest, path
                args.output.write_text(json.dumps({'format': 'openciv2-hotseat-desktop/1', 'passed': True,
                    'checks': checks, 'identity': build, 'compiledSources': compiled, 'contentInputs': content,
                    'map': identity.sha(args.world_map) if args.world_map else None, 'reportingInputs': reporting,
                    'command': command, 'invokedArtifacts': artifacts}, indent=2) + '\n')

            first = playable('Seat One')
            active_cursor(first)
            if args.city_review:
                # The handoff can settle before the full atlas and menu are drawn.
                wait(lambda s: s.get('mapDrawn') and (s.get('commandState', {}).get('password') or {}).get('enabled'))
                capture('authenticated-map')
            if args.roster:
                def private(fragment):
                    state = wait(lambda s: fragment in (s.get('handoffText') or ''))
                    assert not state.get('play') and not state.get('cities') and not state.get('mapDrawn')
                    return state

                def proceed():
                    click('continue', 'handoffControls')

                def restored():
                    state = playable('Seat One')
                    # Allow the restored map and menu to finish layout after re-binding.
                    wait(lambda s: s.get("mapDrawn") and not s.get("handoff"))
                    time.sleep(.65)
                    assert state['play']['Turn'] == first['play']['Turn']
                    assert state['play']['Units'] == first['play']['Units']
                    return state

                assert not first['commandState']['timer']['enabled']
                driver.chord('Control_L', 't')
                time.sleep(.35)
                assert not read().get('handoff')
                restored()
                checks.append({'name': 'non-host-timer-denied'})
                capture('entered')
                source = args.wrong_mode_save.resolve()
                digest = identity.sha(source)
                click('new-game')
                wait(lambda s: s.get('kind') == 'new-game-setup')
                click('local'); click('hotseat-load')
                click('load-path'); driver.chord('Control_L', 'a'); type_text(str(source))
                click('load')
                wait(lambda s: not s.get('busy') and 'single-player save' in s.get('message', ''))
                assert digest == identity.sha(source)
                capture('wrong-mode')
                checks.append({'name': 'refused-single-save', 'fixture': digest})
                click('return')
                restored()
                for route in ('shortcut', 'menu', 'mnemonic'):
                    if route == 'menu':
                        driver.play_command(window, wait, 'single-player.menu/classic.GAME/131')
                    elif route == 'shortcut':
                        driver.chord('Control_L', 'w')
                    else:
                        driver.chord('Alt_L', 'g'); time.sleep(.3); driver.key('w')
                    private('new password')
                    click('cancel', 'handoffControls')
                    restored()
                    checks.append({'name': 'cancel-password-' + route})
                driver.chord('Control_L', 'j')
                if not capacity:
                    private('available civilization')
                    capture('candidates')
                    click('cancel', 'handoffControls')
                    restored()
                    driver.play_command(window, wait, 'single-player.menu/classic.GAME/130')
                    private('available civilization')
                    proceed()
                    wait(lambda s: s.get('handoff') and 'available civilization' not in s.get('handoffText',''))
                    capture('name')
                    click('join', 'handoffControls')
                    driver.chord('Control_L', 'a'); type_text('Joined Leader')
                    proceed()
                    private('gender')
                    capture('gender')
                    proceed()
                    private('joined the game')
                    capture('welcome')
                    proceed()
                    restored()
                    driver.chord('Alt_L', 'g'); time.sleep(.3); driver.key('j')
                notice = private('already has 7 players' if capacity else 'No computer civilizations remain')
                capture('capacity' if capacity else 'no-ai')
                proceed()
                restored()
                # Exercise each route against the same private binding. The
                # number of fields distinguishes these from the profile sheet.
                for code, mnemonic, shortcut, fields in (
                    ('101', 'o', 'o', 11), ('103', 'c', 'e', 11),
                    ('104', 'm', 'y', 4), ('105', 'f', None, 0)
                ):
                    for route in ('menu', 'mnemonic', 'shortcut'):
                        if route == 'menu':
                            driver.play_command(window, wait, 'single-player.menu/classic.GAME/' + code)
                        elif route == 'mnemonic':
                            driver.chord('Alt_L', 'g'); time.sleep(.3); driver.key(mnemonic)
                        elif shortcut:
                            driver.chord('Control_L', shortcut)
                        else:
                            continue
                        state = wait(lambda s: s.get('optionsOpen'))
                        values = state.get('optionFields') or {}
                        assert sum(key.startswith('options.field.') for key in values) == fields
                        capture('game-' + code + '-' + route)
                        driver.key('Escape')
                        wait(lambda s: not s.get('optionsOpen'))
                        restored()
                        checks.append({'name': code + '-' + route})
                click('save')
                saved = storage / 'Generated.HOT'
                wait(lambda s: s.get('message', '').startswith('Saved to ') and saved.exists())
                if not capacity: assert b'Joined Leader\x00' in saved.read_bytes()
                checks.append({'name': 'after-join', 'notice': notice['handoffText'], 'save': identity.sha(saved)})
                finish_review()
                return
            set_password('Seat One')
            click('password'); password_prompt('current password'); secret_reply(secrets['Seat One'].lower())
            password_prompt('Incorrect password'); click('continue', 'handoffControls')
            wait(lambda s: not s.get('handoff') and (s.get('play') or {}).get('CanAct'))
            wait(lambda s: s.get('commandState', {}).get('password', {}).get('enabled'))
            driver.chord('Control_L', 'w'); password_prompt('current password'); secret_reply(secrets['Seat One'])
            password_prompt('new password'); click('cancel', 'handoffControls')
            wait(lambda s: not s.get('handoff') and (s.get('play') or {}).get('CanAct'))
            checks.append({'name': 'incorrect-old-password-and-cancelled-change'})
            position = first['play']['Units'][0]['Unit']['Position']; click('locate')
            first = wait(lambda s: s.get('cursor') == position and s.get('mapDrawn'))
            checks.append({'name': 'first-authenticated-player', 'state': first})
            Path(str(args.output) + '.first.json').write_text(json.dumps(first, indent=2))
            if args.city_review:
                assert not first['menu']['toggle-mode'][-1]['enabled']
                driver.chord('Control_L', 'k')
                time.sleep(.3)
                blocked = read()
                assert not blocked['editorOpen'] and not blocked.get('handoff') and not blocked.get('optionsOpen')
                assert not blocked['menu']['toggle-mode'][-1]['enabled']
                assert blocked['play']['Observation'] == first['play']['Observation'] and blocked['command'] == first['command']
                capture('protected-cheat-disabled')
            subprocess.run(['import', '-window', str(window), str(args.output) + '.first.png'], check=True, timeout=10)
            click('city.found')
            state = wait(lambda s: s.get('textInput') and (s.get('command') or {}).get('Interaction'))
            driver.click(window, state['textInput']); driver.chord('Control_L', 'a'); type_text('Hidden One')
            click('0', 'choices')
            # Dismiss the founding report explicitly, without relying on timeout.
            wait(lambda s: 'Hidden One' in (s.get('prompt') or '') and (s.get('choices') or {}).get('0'))
            click('0', 'choices')
            # Founding can consume the last unit and begin an automatic handoff
            # after CanAct first becomes true. Never click through the gate.
            settled = wait(lambda s: s.get('handoff') or
                           (s.get('play') or {}).get('CanAct') and (s.get('controls', {}).get('end') or {}).get('enabled'))
            if not settled.get('handoff'):
                driver.click(window, settled['controls']['end'])
            wait(lambda s: s.get('handoff'))
            second = playable('Seat Two')
            active_cursor(second)
            if args.city_review:
                assert "Hidden One" not in json.dumps(second) and not second.get("cityOpen")
                capture("other-seat")
                click("end")
                returned = playable("Seat One")
                assert any(c["Name"] == "Hidden One" for c in returned["cities"]["Records"])
                driver.chord("Shift_L", "c")
                wait(lambda s: s.get("findResults"))
                click("find.open")
                shown = wait(lambda s: s.get("cityOpen") and (s.get("cityControls", {}).get("tile.20") or {}).get("enabled"))
                capture("owner-city")

                def report(s):
                    return (s.get("city") or {}).get("City") or {}

                def action(key):
                    click(key, "cityControls")

                def ready(s):
                    return s.get("cityOpen") and not s.get("prompt") and (s["cityControls"].get("close") or {}).get("enabled")

                original = report(shown)

                def worked(city):
                    return [t["Index"] for t in city["Tiles"] if t["Worked"]]

                assert original["Name"] == "Hidden One" and worked(original) == [15, 20]
                assert not wait(lambda s: s["cityControls"].get("sell.1"))["cityControls"]["sell.1"]["enabled"]
                action("tile.15")
                free = wait(lambda s: ready(s) and worked(report(s)) == [20])
                assert len(report(free)["Citizens"]["Specialists"]) == 1
                capture("specialist")
                action("tile.3")
                moved = wait(lambda s: ready(s) and worked(report(s)) == [3, 20])
                assert not report(moved)["Citizens"]["Specialists"]
                capture("reassigned")
                for detail in ["happiness", "support-map", "production-tab", "information", "units"]:
                    action(detail)
                    page = wait(lambda s: s.get("cityDetail") == detail)
                    assert worked(report(page)) == [3, 20]
                    capture(detail)
                action("local.0")
                wait(lambda s: s["cityControls"].get("order.cancel"))
                capture("orders")
                action("order.cancel")
                wait(lambda s: ready(s) and not s["cityControls"].get("order.cancel"))
                action("view")
                wait(lambda s: s.get("panorama"))
                capture("panorama")
                driver.key("Escape")
                wait(lambda s: ready(s) and not s.get("panorama"))
                action("production")
                options = wait(lambda s: s.get("prompt") and s.get("focusedReply") == 3)
                capture("options")
                assert "2" in options["choices"] and "3" in options["choices"]
                for item, kind in ((3, 3), (-2, 1), (-41, 2)):
                    def help_box(s):
                        return (s.get("productHelp") or {}).get(str(item)) or {}

                    box = help_box(wait(lambda s: help_box(s).get("height", 0) > 0))
                    if box["y"] + box["height"] > height - 40:
                        driver.move(window, box["x"] - 70, height - 130)
                        driver.button(5, 1)
                        driver.button(5, 0)
                        wait(lambda s: help_box(s).get("y", height) < box["y"])
                    click(str(item), "productHelp")
                    article = wait(lambda s: s.get("encyclopediaSelection"))
                    selected = article["encyclopediaSelection"]
                    assert selected["Kind"] == kind and selected["RuleSlot"] == abs(item)
                    assert selected["description"] and selected["selected"] >= 0
                    capture("help-" + str(kind))
                    driver.key("Escape")
                    returned = wait(lambda s: not s.get("encyclopediaOpen") and s.get("focusedReply") == item)
                    assert returned["command"] == options["command"]
                    checks.append(dict(name="caller", topic=article["encyclopediaTopic"], view=selected, reply=item))
                click("2", "choices")
                changed = wait(lambda s: ready(s) and report(s)["Production"]["Item"] == 2)
                assert report(changed)["Production"]["Stock"] == original["Production"]["Stock"]
                action("buy")
                question = wait(lambda s: s.get("prompt") and s.get("focusedReply") == 0)
                assert set(question["choices"]) == {"0"} and "16" in question["prompt"]
                capture("purchase")
                click("0", "choices")
                settled = wait(ready)
                assert report(settled)["Production"] == report(changed)["Production"]
                action("close")
                wait(lambda s: not s.get("cityOpen") and s["play"]["CanAct"])
                click("end")
                gate = wait(lambda s: s.get("handoff"))
                assert (
                    not gate["mapDrawn"]
                    and not gate.get("city")
                    and not gate.get("cities")
                    and "Hidden One" not in json.dumps(gate)
                )
                other = playable("Seat Two")
                assert "Hidden One" not in json.dumps(other) and not other.get("cityOpen")
                capture("second-private")
                click("end")
                again = playable("Seat One")
                assert again["play"]["ActiveUnit"]
                driver.chord("Shift_L", "c")
                wait(lambda s: s.get("findResults"))
                click("find.open")
                reopened = wait(lambda s: ready(s) and report(s).get("Name") == "Hidden One")
                assert report(reopened)["Production"]["Item"] == 2 and worked(report(reopened)) == [3, 20]
                capture("return")
                checks.append(dict(name="management", before=original, after=report(settled), restored=report(reopened)))

                action("close")
                wait(lambda s: not s.get("cityOpen") and s.get("play", {}).get("CanAct"))

                def rotate():
                    state = wait(lambda s: s.get("handoff") or (s.get("play") or {}).get("CanAct"))
                    if not state.get("handoff"):
                        click("end")
                        wait(lambda s: s.get("handoff"))
                    next_seat = playable("Seat Two")
                    assert all(name not in json.dumps(next_seat) for name in ("Hidden One", "Hidden Two"))
                    click("end")
                    return playable("Seat One")

                for i in (1, 2):
                    before = wait(lambda s: s.get("mode") == "MoveUnits" and (s.get("play") or {}).get("CanAct"))
                    driver.key("Next")
                    wait(
                        lambda s: s.get("handoff")
                        or s.get("command") != before.get("command")
                        and (s.get("play") or {}).get("CanAct")
                    )
                    owner = rotate()
                    assert any(
                        u["Unit"]["Type"]["Value"] == 0 and u["Unit"]["Position"] == {"X": 60 + i, "Y": 8 + i}
                        for u in owner["play"]["Units"]
                    ), owner["play"]["Units"]
                click("city.found")
                entry = wait(lambda s: s.get("textInput") and (s.get("command") or {}).get("Interaction"))
                driver.click(window, entry["textInput"])
                driver.chord("Control_L", "a")
                type_text("Hidden Two")
                click("0", "choices")
                wait(lambda s: "Hidden Two" in (s.get("prompt") or "") and s.get("choices", {}).get("0"))
                click("0", "choices")
                owner = rotate()
                assert len(owner["cities"]["Records"]) == 2
                assert sum(u["Unit"]["Type"]["Value"] == 2 for u in owner["play"]["Units"]) == 1
                capture("production-complete")
                driver.chord("Shift_L", "c")
                wait(lambda s: len(s.get("findResults") or []) == 2)
                click("find.open")
                initial = report(wait(ready))
                action("next")
                next_city = report(wait(lambda s: ready(s) and report(s)["Name"] != initial["Name"]))
                assert {initial["Name"], next_city["Name"]} == {"Hidden One", "Hidden Two"}
                assert initial["Owner"] == next_city["Owner"] and initial["City"] != next_city["City"]
                capture("next-city")
                action("previous")
                wait(lambda s: ready(s) and report(s)["City"] == initial["City"])
                capture("previous-city")
                checks.append(dict(name="cycle", cities=owner["cities"]["Records"]))
                action("close")
                wait(lambda s: not s.get("cityOpen") and (s.get("play") or {}).get("CanAct"))
                finish_review()
                return
            set_password('Seat Two')
            assert 'Hidden One' not in json.dumps(second)
            checks.append({'name': 'second-player-private-view', 'state': second})
            click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
            saved = storage / 'Generated.HOT'; assert saved.is_file()
            Path(str(args.output) + '.HOT').write_bytes(saved.read_bytes())
            checks.append({'name': 'classic-hot-save', 'sha256': identity.sha(saved)})
            subprocess.run(['import', '-window', str(window), str(args.output) + '.second.png'], check=True, timeout=10)
            # Actual N03 expiry on the dispatcher drives the next concealed handoff.
            state = wait(lambda s: s.get('handoff'), seconds=setup_limit + 15)
            assert not state['mapDrawn'] and state['cities'] is None
            checks.append({'name': 'native-timer-handoff', 'state': state})
            returned = playable('Seat One')
            assert any(c['Name'] == 'Hidden One' for c in returned['cities']['Records'])
            checks.append({'name': 'restored-first-player-view', 'state': returned})
            assert password_handoff_checked
            wait(lambda s: s.get('commandState', {}).get('password', {}).get('enabled'))
            driver.chord('Control_L', 'w'); password_prompt('current password'); secret_reply(secrets['Seat One'])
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

            def load(path, with_content=False):
                # Allow a just-completed save to restore the caller's menu.
                def available(s):
                    return (s.get('commandState') or {}).get('new-game', {}).get('enabled')
                caller = wait(available)['play']
                click('new-game')
                # A menu can dismiss during the refresh. Only reopen this
                # non-mutating chooser on the same idle seat and turn.
                until = time.monotonic() + 3
                while time.monotonic() < until and read().get('kind') != 'new-game-setup':
                    time.sleep(.05)
                state = read()
                if state.get('kind') == 'hotseat' and available(state) and not state.get('handoff'):
                    assert state['play']['Ruler'] == caller['Ruler'] and state['play']['Turn'] == caller['Turn']
                    click('new-game')
                wait(lambda s: s.get('kind') == 'new-game-setup')
                enter('directory', str(data) if with_content or path.suffix != '.oc2save' else ''); enter('seed', '99')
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
                assert not decision['ready'] and not decision['commandState']['save']['enabled']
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
            if args.review_width:
                # CanAct can precede the menu refresh after authentication.
                for route in ('shortcut', 'menu', 'mnemonic'):
                    menu_ready = wait(lambda s: s.get('commandState', {}).get('timer', {}).get('enabled'))
                    assert menu_ready['play']['Ruler'] == 'Seat Two' and menu_ready['play']['Turn'] == resumed['play']['Turn']
                    if route == 'menu':
                        driver.play_command(window, wait, 'single-player.menu/classic.GAME/132')
                    elif route == 'shortcut':
                        driver.chord('Control_L', 't')
                    else:
                        driver.chord('Alt_L', 'g'); time.sleep(.3); driver.key('t')
                    state = wait(lambda s: s.get('handoff') == 'Turn timer' and s.get('handoffFocused'))
                    assert f'Current limit: {setup_limit} seconds' in state['handoffText'], state['handoffText']
                    capture('timer-' + route)
                    click('cancel', 'handoffControls')
                    wait(lambda s: not s.get('handoff'))
                    assert playable('Seat Two')['play']['Turn'] == resumed['play']['Turn']
            # Start scenario has a separate F06/S01/count/selection candidate.
            # Author it over our protected HOT, retaining both saved passwords.
            entry_dir = root / 'entry'; entry_dir.mkdir(); entry = entry_dir / 'start.SCN'
            entry_command = ['dotnet', str(args.probe), '--desktop-new-scenario', str(saved), str(entry)]
            subprocess.run(entry_command, check=True, stdout=log, stderr=subprocess.STDOUT)
            entry_message = 'Private native %STRING0 世界' if args.native_scenario else 'Private new hotseat scenario message'
            entry_events = entry_dir / 'EVENTS.TXT'
            entry_events.write_text('@BEGINEVENTS\n@IF\nScenarioLoaded\n@THEN\nText\n' + entry_message + '\nENDTEXT\nJustOnce\n@ENDIF\n@ENDEVENTS\n')
            briefing = entry_dir / 'start.TXT'
            briefing.write_text('@SCENARIO\n@TITLE=%STRING0 briefing\n^^Technology %NUMBER0/10\n^^Dates %STRING1 to %STRING2\nAuthored hotseat instructions.\n\n@END\n')
            turn_message = 'Retained hotseat turn %STRING0 世界'
            turn_event = {'id': 'event.turn', 'trigger': {'type': 'turn',
                'turn': 'every' if args.turn_event == 'initial' else second['play']['Turn'] + 1}, 'once': True,
                'actions': {'showText': {'lines': [turn_message]}, 'playSound': {'sound': 'sound.native'},
                    'changeTreasury': {'receiver': {'civilizationSlot': 2}, 'amount': 31}}} if args.turn_event else None
            package = create_package(root / 'native', entry, rules, entry_message,
                (rule_task_source() if args.scenario_rules else turn_event_task_source(second['play']['Gold'] + 36) if args.turn_event else task_source(args.joint_tasks)) if args.scenario_scripts else None,
                ['civilizations', 'units', 'cities', 'map', 'variables'] if args.scenario_rules else ['civilizations', 'units'] if args.joint_tasks else None,
                turn_event, ['scenario.change-money', 'scenario.dialog', 'scenario.create-unit', 'scenario.give-technology',
                             'scenario.set-boolean', 'scenario.set-integer'] if args.scenario_rules else None,
                classic_rules=next(p for p in data.iterdir() if p.name.lower() == 'rules.txt')) if args.native_scenario else None
            native_sources = {str(p.relative_to(package.parent)): identity.sha(p) for p in package.parent.rglob('*') if p.is_file()} if package else None
            authored_entry = {'scenario': identity.sha(entry), 'events': entry_events.read_text(),
                              'briefing': briefing.read_text(), 'command': entry_command}
            player_command = None
            if args.joint_tasks:
                # Keep the preceding Classic HOT qualification on its game-only host.
                # The explicit player task launcher then resumes that exact fixture.
                driver.close_window(window); assert process.wait(timeout=10) == 0
                observation.unlink()
                player_command = [*args.adapter, '--script', str(player_script), '--steps', '1', '--game', 'new',
                    '--observe', str(observation), '--storage-directory', str(storage), '--renderer-settings', str(root / 'renderer.json')]
                process = subprocess.Popen(player_command, stdout=log, stderr=subprocess.STDOUT)
                wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
                window = driver.window_for(process.pid)
                if window is None: raise RuntimeError('No joint-task native window')
                driver.wait_placement(window)
                review_layout()
                enter('directory', str(data)); enter('seed', '99'); enter('load-path', str(resumed_file)); click('hotseat'); click('load')
                playable('Seat Two')
                wait(lambda s: (s.get('commandState') or {}).get('new-game', {}).get('enabled') and not s.get('handoff'))

            def start_scenario(path):
                click('new-game'); wait(lambda s: s.get('kind') == 'new-game-setup')
                enter('directory', str(data)); enter('seed', '99')
                # Declared variables belong to the native scenario package;
                # the ordinary custom-game field has no scenario owner.
                if rules and not args.scenario_rules: enter('gameplay-path', str(rules))
                native = package is not None and path == entry
                enter('load-path', str(package if native else path)); click('hotseat'); click('native-scenario' if native else 'scenario')
                if native:
                    choose('native-locale', 1); choose('native-scenario', 0)
                    if args.scenario_scripts: choose('native-scripts', 0)

            start_scenario(bad)
            wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'] and 'could not be read' in s.get('message', ''))
            click('return'); preserved = playable('Seat Two')
            assert preserved['play']['Turn'] == resumed['play']['Turn']
            checks.append({'name': 'failed-hot-scenario-preserves-game'})

            def private_scenario(wrong=False):
                start_scenario(entry)
                gate = question('scenario-access')
                assert gate['kind'] == 'new-game-setup' and 'Hidden One' not in json.dumps(gate)
                assert entry_message not in json.dumps(gate)
                assert gate['prompt']['Fields'][0]['Secret']
                if wrong:
                    enter('password', secrets['Seat Two'].lower()); click('accept')
                    rejected = wait(lambda s: (s.get('prompt') or {}).get('Id') == 'scenario-access'
                                    and 'Incorrect password' in s['prompt']['Description'])
                    assert entry_message not in json.dumps(rejected)
                    checks.append({'name': 'private-scenario-password-rejection', 'state': rejected})
                enter('password', secrets['Seat Two'])
                assert secrets['Seat Two'] not in json.dumps(read())
                driver.chord('Control_L', 'z')
                if wrong:
                    subprocess.run(['import', '-window', str(window), str(args.output) + '.scenario-password.png'], check=True, timeout=10)
                click('accept')
                decision = question('scenario-load-decision')
                assert entry_message in decision['prompt']['Description']
                assert 'Hidden One' not in json.dumps(decision)
                return decision

            private_scenario(wrong=True)
            subprocess.run(['import', '-window', str(window), str(args.output) + '.scenario-decision.png'], check=True, timeout=10)
            click('cancel-setup')
            wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'])
            click('return'); preserved = playable('Seat Two')
            assert preserved['play']['Turn'] == resumed['play']['Turn']
            checks.append({'name': 'cancelled-hot-scenario-preserves-game'})

            def scenario_preparation():
                private_scenario(); click('accept')
                state = question('scenario-briefing')
                assert state['prompt']['Title'] == ('fr package briefing' if package else 'Authored campaign briefing')
                assert '17/10' in state['prompt']['Description']
                if package: assert 'Literal %STRING0 世界' in state['prompt']['Description']
                else: assert '%STRING' not in state['prompt']['Description'] and '%NUMBER' not in state['prompt']['Description']
                subprocess.run(['import', '-window', str(window), str(args.output) + '.scenario-briefing.png'], check=True, timeout=10)
                click('accept'); choose('scenario-difficulty', 2)
                state = question('scenario-options')
                assert all(state['controls'][name]['enabled'] for name in ('open', 'kill', 'starts', 'chat', 'production', 'movement'))
                click('accept'); choose('hotseat-timer', 3 if args.timed_replay else 0)
                return question('hotseat-count')

            scenario_preparation(); click('back'); question('native-retry' if package else 'scenario-file'); click('cancel-setup')
            wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'])
            click('return'); playable('Seat Two')
            checks.append({'name': 'hot-scenario-count-retries-file'})
            count = scenario_preparation()
            two = next(row['Id'] for row in count['prompt']['Options'] if row['Label'] == '2')
            choose('hotseat-count', two)
            for civilization, name, previous in ((2, 'Scenario Two', 'Seat Two'), (1, 'Scenario One', 'Seat One')):
                state = question('scenario-human')
                if civilization == 1:
                    assert all(row['Id'] != 2 for row in state['prompt']['Options'])
                    assert [row['Id'] for row in state['prompt']['Claimed']] == [2]
                    assert not state['controls']['claimed-2']['enabled']
                capture('sides-' + str(civilization))
                choose('scenario-human', civilization); question('scenario-human-name')
                enter('leader', name); click('accept'); choose('scenario-human-gender', 0)
                secrets[name] = secrets[previous]
            if args.turn_event:
                settled_version = b'OC2HOT05' if args.scenario_scripts else b'OC2HOT04'
                task_status = 'Ready' if args.turn_event == 'initial' else 'Paused'

                def approve_tasks():
                    if args.scenario_scripts:
                        approval = question('resume-hotseat-scenario-scripts')
                        assert 'task.main' in approval['prompt']['Description']
                        choose('resume-hotseat-scenario-scripts', 0)

                def save_event(name, artifact):
                    path = storage / name
                    def signature():
                        try:
                            info = path.stat(); return info.st_ino, info.st_mtime_ns, info.st_size
                        except FileNotFoundError: return None
                    before = signature(); click('save')
                    wait(lambda s: s.get('message', '').startswith('Saved to ') and signature() is not None and signature() != before)
                    image = path.read_bytes()
                    Path(str(args.output) + '.' + artifact + '.oc2save').write_bytes(image)
                    return image

                def checkpoint(image, version):
                    def block(value, offset, allow_empty=False):
                        size, = struct.unpack_from('<i', value, offset)
                        assert (0 if allow_empty else 1) <= size <= len(value) - offset - 36
                        return value[offset + 4:offset + 4 + size], offset + 4 + size
                    assert image[:8] == (b'OC2DHT03' if args.scenario_scripts else b'OC2DHT01') and hashlib.sha256(image[:-32]).digest() == image[-32:]
                    engine, offset = block(image, 8); resources, offset = block(image, offset)
                    assert engine[:8] == version and hashlib.sha256(engine[:-32]).digest() == engine[-32:]
                    check_resources(resources)
                    # OC2DHT's view and timer fields precede the optional task archive.
                    offset += 9 # Scenario-text flag and cursor coordinates.
                    for size in (6, 6, 2, 4): # Selected/pending city, paradrop, ship.
                        assert image[offset] in (0, 1)
                        offset += 1 + size * image[offset]
                    offset += 1 # Suppress wonders.
                    assert image[offset] in (0, 1)
                    offset += 1 + 6 * image[offset] # Selected unit.
                    offset += 2 + 19 # City flags and timer.
                    tasks = b''
                    if args.scenario_scripts:
                        tasks, offset = block(image, offset)
                        assert tasks[:8] == b'OC2HST01' and hashlib.sha256(tasks[:-32]).digest() == tasks[-32:]
                    assert offset == len(image) - 32
                    world, _ = block(engine, 10 if version == b'OC2HOT06' else 8)
                    world_path = root / 'event-world.oc2world'; world_path.write_bytes(world)
                    result = subprocess.run(['dotnet', str(args.probe), '--native-event-summary', str(world_path)],
                        check=True, capture_output=True, text=True)
                    comparison = engine
                    if args.scenario_scripts:
                        start = 10 if version == b'OC2HOT06' else 8
                        components = [engine[:start]]; offset = start
                        for _ in range(6):
                            component, offset = block(engine, offset); components.append(component)
                        commands, offset = block(engine, offset, allow_empty=True)
                        assert offset == len(engine) - 32
                        if commands:
                            assert commands[:8] == b'OC2CMD01' and hashlib.sha256(commands[:-32]).digest() == commands[-32:]
                            # This fixture issues only treasury commands, with no deadlines.
                            # The ninth u64 is sampled monotonic time, not gameplay state.
                            commands = commands[:72] + bytes(8) + commands[80:-32]
                        comparison = (*components, commands)
                    return comparison, resources, world, json.loads(result.stdout), tasks

                def same_checkpoint(image):
                    restored = checkpoint(image, b'OC2HOT06')
                    assert restored[:3] == captured[:3] and restored[4] == captured[4]

                def pending_event(advance=False):
                    for _ in range(20):
                        # A concealed transition can precede the prompt without
                        # offering input. Only answer a visible, actionable gate.
                        state = wait(lambda s: s.get('kind') == 'hotseat' and (
                            s.get('handoff') and ((s.get('handoffControls') or {}).get('continue') or {}).get('enabled')
                            or s.get('prompt') == turn_message
                            or advance and (s.get('play') or {}).get('CanAct')))
                        if state.get('prompt') == turn_message: return state
                        if (state.get('play') or {}).get('CanAct'):
                            click('end'); wait(lambda s: not (s.get('play') or {}).get('CanAct')); continue
                        assert state['play'] is None and state['command'] is None and state['cities'] is None and not state['mapDrawn']
                        old = (state['handoff'], state['handoffText'])
                        if 'password' in (state.get('handoffControls') or {}):
                            name = 'Scenario One' if 'Scenario One' in state['handoff'] else 'Scenario Two'
                            secret_reply(secrets[name])
                        else: click('continue', 'handoffControls')
                        wait(lambda s: (s.get('handoff'), s.get('handoffText')) != old)
                    raise RuntimeError('Turn event never reached its private prompt')

                if args.turn_event == 'next-round':
                    playable('Scenario Two', forbidden_prompt=turn_message)
                    if args.scenario_scripts:
                        wait(lambda s: (s.get('automation') or {}).get('Status') == 'Running'
                            and (s.get('play') or {}).get('Gold') == second['play']['Gold'] + 5)
                        click('script.pause'); wait(lambda s: (s.get('automation') or {}).get('Status') == 'Paused')
                    initial = checkpoint(save_event('Hotseat-Scenario.oc2save', 'before'), settled_version)
                    assert initial[3]['Consumed'] == [True, False]
                    click('end'); wait(lambda s: not (s.get('play') or {}).get('CanAct'))
                pending = pending_event(advance=args.turn_event == 'next-round')
                assert pending['dialogCaption'] == 'Scenario event' and pending['visiblePrompt'] == pending['prompt']
                capture('event-open')
                assert pending['commandState']['save']['enabled'] and not pending['play']['CanAct']
                if args.scenario_scripts: assert pending['automation']['Status'] == task_status
                image = save_event('Hotseat-Scenario.oc2save', 'pending'); captured = checkpoint(image, b'OC2HOT06')
                assert captured[3]['Consumed'] == [True, False]
                if args.turn_event == 'next-round':
                    assert captured[3]['Turn'] == initial[3]['Turn'] + 1
                    assert captured[3]['Gold'][2] == initial[3]['Gold'][2] + 31
                else:
                    assert captured[3]['Gold'][2] == second['play']['Gold'] + 31
                pending_path = root / 'pending.oc2save'; pending_path.write_bytes(image)
                checks.append({'name': 'turn-event-pending-owner', 'state': pending, 'summary': captured[3], 'phase': args.turn_event})
                subprocess.run(['import', '-window', str(window), str(args.output) + '.turn-pending.png'], check=True, timeout=10)
                corrupt = root / 'corrupt-event.oc2save'; corrupt.write_bytes(image[:-1])
                load(corrupt)
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'] and 'Invalid desktop hotseat save' in s.get('message', ''))
                click('return'); preserved = pending_event()
                assert preserved['command'] == pending['command'] and preserved['play'] == pending['play']
                load(pending_path)
                if args.scenario_scripts:
                    question('resume-hotseat-scenario-scripts'); click('back')
                    wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy']); click('return')
                    preserved = pending_event()
                    assert preserved['command'] == pending['command'] and preserved['automation']['Status'] == task_status
                    same_checkpoint(save_event('Hotseat-Scenario.oc2save', 'approval-cancelled'))
                    checks.append({'name': 'turn-event-cancelled-task-approval-preserves-owner'})
                    load(pending_path); approve_tasks()
                gate = wait(lambda s: s.get('kind') == 'hotseat' and s.get('handoff'))
                assert gate['play'] is None and gate['command'] is None and not gate['mapDrawn']
                click('cancel-load'); wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy']); click('return')
                preserved = pending_event()
                assert preserved['command'] == pending['command'] and preserved['play'] == pending['play']
                same_checkpoint(save_event('Hotseat-Scenario.oc2save', 'preserved'))
                checks.append({'name': 'turn-event-failed-cancelled-load-preserves-owner'})
                shutil.rmtree(package.parent); shutil.rmtree(rules.parent); shutil.rmtree(data); shutil.rmtree(entry_dir); shutil.rmtree(scenario_dir)
                driver.close_window(window); assert process.wait(timeout=10) == 0
                observation.unlink()
                process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT)
                wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
                window = driver.window_for(process.pid)
                if window is None: raise RuntimeError('No cold turn-event resume window')
                driver.wait_placement(window)
                review_layout()
                enter('load-path', str(pending_path)); click('hotseat'); click('load')
                approve_tasks()
                gate = wait(lambda s: s.get('kind') == 'hotseat' and s.get('handoff'))
                assert gate['play'] is None and gate['command'] is None and gate['cities'] is None and not gate['mapDrawn']
                if args.scenario_scripts: assert gate['automation'] is None and gate['scenarioAutomation'] is None
                recipient = pending['play']['Ruler']
                if 'password' in (gate.get('handoffControls') or {}):
                    secret_reply(secrets[recipient].lower())
                    rejected = wait(lambda s: 'Incorrect password' in (s.get('handoffText') or ''))
                    assert rejected['play'] is None and rejected['command'] is None and not rejected['mapDrawn']
                    subprocess.run(['import', '-window', str(window), str(args.output) + '.turn-concealed.png'], check=True, timeout=10)
                restored = pending_event()
                assert restored['dialogCaption'] == 'Scenario event' and restored['visiblePrompt'] == restored['prompt']
                capture('event-resume')
                assert restored['command'] == pending['command'] and restored['play'] == pending['play']
                if args.scenario_scripts: assert restored['automation']['Status'] == task_status
                same_checkpoint(save_event('Hotseat-Loaded.oc2save', 'restored'))
                checks.append({'name': 'turn-event-cold-private-exact-resume', 'state': restored})
                spec = restored['command']['Interaction']['Spec']
                choice = spec['DefaultChoice'] if spec['DefaultChoice'] is not None else spec['Choices'][0]
                click(str(choice), 'choices')
                wait(lambda s: s.get('prompt') != turn_message)
                completed = playable(forbidden_prompt=turn_message)
                current_seat = completed['play']['Ruler']
                assert current_seat == ('Scenario Two' if args.turn_event == 'initial' else 'Scenario One')
                expected_gold = captured[3]['Gold'][2]
                if args.scenario_scripts:
                    if args.turn_event == 'next-round':
                        assert completed['automation']['Status'] == 'Paused'
                        held = checkpoint(save_event('Hotseat-Loaded.oc2save', 'event-completed-task-paused'), settled_version)
                        assert held[3]['Consumed'] == [True, True] and held[3]['Gold'][2] == expected_gold and held[4] == captured[4]
                        click('script.pause')
                    expected_gold += 18 if args.turn_event == 'initial' else 13
                    completed = wait(lambda s: (s.get('automation') or {}).get('Status') == 'Completed' and (s.get('play') or {}).get('CanAct'))
                    checks.append({'name': 'turn-event-task-prefix-and-tail-once', 'state': completed})
                done = save_event('Hotseat-Loaded.oc2save', 'completed'); settled = checkpoint(done, settled_version)
                assert settled[3]['Consumed'] == [True, True] and settled[3]['Gold'][2] == expected_gold
                assert settled[3]['Units'] == captured[3]['Units'] and settled[1] == captured[1]
                done_path = root / 'completed.oc2save'; done_path.write_bytes(done)
                load(done_path); approve_tasks(); resumed = playable(current_seat, forbidden_prompt=turn_message)
                assert resumed['play'] == completed['play']
                if args.scenario_scripts: assert resumed['automation']['Status'] == 'Completed'
                click('end'); next_seat = playable(forbidden_prompt=turn_message)
                assert next_seat['play']['Ruler'] != current_seat
                click('end'); returned = playable(current_seat, forbidden_prompt=turn_message)
                assert returned['play']['Turn'] == completed['play']['Turn'] + 1
                after_round = checkpoint(save_event('Hotseat-Loaded.oc2save', 'next-round'), settled_version)
                assert after_round[3]['Consumed'] == [True, True] and after_round[3]['Gold'][2] == expected_gold
                if args.scenario_scripts: assert returned['automation']['Status'] == 'Completed' and after_round[4] == settled[4]
                checks.append({'name': 'turn-event-consumed-once-and-normal-handoffs', 'state': returned, 'summary': settled[3]})
                build = json.loads(Path(str(observation) + '.identity.json').read_text())
                compiled = validate(build, desktop_automation=args.custom_scenario == 'hooks' or args.scenario_scripts)
                assert all(secret not in json.dumps(checks) for secret in secrets.values() if secret)
                driver.close_window(window); assert process.wait(timeout=10) == 0
                for path, digest in {**content, **artifacts, **reporting}.items(): assert identity.sha(Path(path)) == digest, path
                args.output.write_text(json.dumps({'format': 'openciv2-hotseat-turn-event-desktop/1', 'passed': True, 'identity': build,
                    'checks': checks, 'compiledSources': compiled, 'reportingInputs': reporting, 'invokedArtifacts': artifacts,
                    'contentInputs': content, 'authoredNativeSources': native_sources, 'command': command,
                    'scenarioScripts': args.scenario_scripts}, indent=2) + '\n')
                print(f'{len(checks)} graphical hotseat turn-event checks passed.', flush=True)
                return
            if args.scenario_scripts:
                scenario_key = 'scenarioAutomation' if args.joint_tasks else 'automation'
                pause_scenario = 'scenario-script.pause' if args.joint_tasks else 'script.pause'
                branch_reply = '1' if args.scenario_rules == 'revoke' else '0'

                def save_rules(leaf, label):
                    path = storage / leaf
                    def signature():
                        return (path.stat().st_mtime_ns, path.stat().st_size) if path.exists() else None
                    before = signature(); click('save')
                    wait(lambda s: s.get('message', '').startswith('Saved to ') and signature() != before)
                    image = path.read_bytes()
                    Path(str(args.output) + '.' + label + '.oc2save').write_bytes(image)
                    return image

                def actor_rules(enabled, allowance=None):
                    state = wait(lambda s: (s.get('play') or {}).get('CanAct') and s['play']['Ruler'] == 'Scenario Two')
                    worker, = [u['Unit'] for u in state['play']['Units'] if u['Unit']['Type']['Value'] == 0]
                    target = {k: worker[k] for k in ('Slot', 'Token')}
                    # The private operation can return in View with no selection.
                    # Use the visible worker instead of tabbing into the old unit list.
                    if state['play']['ActiveUnit'] != target or state['selectedUnit'] != target:
                        camera, box = state['camera'], state['worldMap']
                        x = camera['X'] + worker['Position']['X'] * 32 * camera['Zoom']
                        y = camera['Y'] + worker['Position']['Y'] * 16 * camera['Zoom']
                        assert 0 < x < box['width'] and 0 < y < box['height']
                        driver.move(window, box['x'] + x, box['y'] + y)
                        driver.button(1, 1)
                        driver.button(1, 0)
                    state = wait(lambda s: s.get('selectedUnit') == target and (s.get('play') or {}).get('ActiveUnit') == target
                                 and s['play']['CanAct'] and s['commandState']['password']['enabled']
                                 and (s.get('terrainWork') or {}).get('Ready'))
                    ships = [u for u in state['play']['Units'] if u['Unit']['Type']['Value'] == 33]
                    assert len(ships) == 1
                    work = next(o for o in state['terrainWork']['Options'] if o['Id'] == 4)
                    assert (work['Rejection'] is None) == enabled
                    assert 'Hidden One' not in json.dumps(state) and state['productionChoices'] is None
                    if allowance is not None: assert ships[0]['MovementAllowance'] == allowance
                    return state, ships[0]['MovementAllowance']
                if args.joint_tasks:
                    playable('Scenario Two')
                    wait(lambda s: (s.get('automation') or {}).get('Status') == 'Ready'
                         and s['automation']['CanStart'])
                    wait(lambda s: (s.get('scenarioAutomation') or {}).get('Status') == 'Running')
                    click('script.start')
                # Wait through first-seat authentication without replying to the authored branch.
                for _ in range(20):
                    state = wait(lambda s: s.get('kind') == 'hotseat' and (s.get('handoff') or s.get('prompt') == 'Private saved scenario branch'))
                    if state.get('prompt') == 'Private saved scenario branch': break
                    assert state['play'] is None and state['automation'] is None and state['scenarioAutomation'] is None and not state['mapDrawn']
                    if 'password' in (state.get('handoffControls') or {}):
                        secret_reply(secrets['Scenario One' if 'Scenario One' in state['handoff'] else 'Scenario Two'])
                    else: click('continue', 'handoffControls')
                else: raise RuntimeError('Scenario task never reached its private branch')
                assert state['dialogCaption'] == 'Scenario  ·  Choose a response' and state['visiblePrompt'] == state['prompt']
                capture('script-open')
                assert state['scenarioScripts']['enabled'] and state['play']['Ruler'] == 'Scenario One'
                if args.joint_tasks:
                    assert state['automation']['Status'] == 'Ready' and not state['automation']['CanStart']
                    checks.append({'name': 'joint-player-suspended-for-private-scenario-choice', 'state': state})
                click(pause_scenario); wait(lambda s: (s.get(scenario_key) or {}).get('Status') == 'Paused')
                chosen, saved_timer = driver.save_decision(window, wait, storage, timed=args.timed_replay)
                checks.append({'name': 'private-ctrl-s-cancel-write-failure-retry', 'timer': saved_timer})
                task_save = root / 'paused.oc2save'; task_save.write_bytes(chosen.read_bytes())
                assert task_save.read_bytes().startswith(b'OC2DHT03') and task_save.read_bytes()[12:20] == b'OC2HOT05'
                subprocess.run(['import', '-window', str(window), str(args.output) + '.scenario-task.png'], check=True, timeout=10)
                checks.append({'name': 'scenario-private-paused-save', 'state': read(), 'sha256': identity.sha(task_save)})
                shutil.rmtree(package.parent); shutil.rmtree(rules.parent); shutil.rmtree(data)
                if args.joint_tasks: player_script.unlink()
                # A malformed image and cancelled script approval preserve the live private choice.
                corrupt = root / 'corrupt-tasks.oc2save'; corrupt.write_bytes(task_save.read_bytes()[:-1])
                load(corrupt)
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'] and 'Invalid desktop hotseat save' in s.get('message', ''))
                click('return'); wait(lambda s: s.get('prompt') == 'Private saved scenario branch')
                load(task_save); question('resume-hotseat-scenario-scripts'); click('back')
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy']); click('return')
                wait(lambda s: s.get('prompt') == 'Private saved scenario branch')
                checks.append({'name': 'scenario-task-failed-cancelled-load-isolation'})
                if args.scenario_rules:
                    pending_rules = checkpoint_parts(task_save.read_bytes())
                    Path(str(args.output) + '.pending.oc2save').write_bytes(task_save.read_bytes())
                    original_pid = process.pid
                    click(branch_reply, 'choices'); original_return = playable('Scenario Two')
                    assert original_return[scenario_key]['Status'] == 'Paused'
                    prefix_gold = original_return['play']['Gold']
                    assert prefix_gold == second['play']['Gold'] + 5
                    _, enabled_allowance = actor_rules(True)
                    click(pause_scenario)
                    reference = wait(lambda s: (s.get(scenario_key) or {}).get('Status') == 'Completed' and (s.get('play') or {}).get('CanAct'))
                    assert reference['play']['Gold'] == prefix_gold + 13
                    final_allowance = enabled_allowance - (6 if args.scenario_rules == 'revoke' else 0)
                    actor_rules(args.scenario_rules == 'keep', final_allowance)
                    reference_parts = checkpoint_parts(save_rules('Hotseat-Scenario.oc2save', 'uninterrupted'))
                    checks.append({'name': 'combined-rules-uninterrupted-branch', 'branch': args.scenario_rules,
                                   'state': reference, 'enabledAllowance': enabled_allowance, 'finalAllowance': final_allowance})
                driver.close_window(window); assert process.wait(timeout=10) == 0
                observation.unlink()
                resume_command = [*args.adapter, '--human', '--observe', str(observation), '--storage-directory', str(storage),
                    '--renderer-settings', str(root / 'renderer.json')] if args.joint_tasks else command
                if args.replay_resume:
                    replay_trace = Path(str(args.output) + '.replay').resolve()
                    assert not replay_trace.exists(), 'Choose a new output prefix for replay qualification'
                    resume_command = list(resume_command)
                    position = resume_command.index('--human') + 1
                    resume_command[position:position] = ['--record', str(replay_trace)]
                process = subprocess.Popen(resume_command, stdout=log, stderr=subprocess.STDOUT)
                wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
                window = driver.window_for(process.pid)
                if window is None: raise RuntimeError('No cold-resume native window')
                driver.wait_placement(window)
                review_layout()
                enter('load-path', str(task_save)); click('hotseat'); click('load')
                if args.joint_tasks:
                    approval = question('resume-hotseat-scenario-scripts')
                    assert 'seat.lua' in approval['prompt']['Description'] and 'task.main' in approval['prompt']['Description']
                choose('resume-hotseat-scenario-scripts', 0)
                gate = wait(lambda s: s.get('kind') == 'hotseat' and s.get('handoff'))
                assert gate['play'] is None and gate['automation'] is None and gate['scenarioAutomation'] is None and not gate['mapDrawn']
                secret_reply(secrets['Scenario One'].lower())
                rejected = wait(lambda s: 'Incorrect password' in (s.get('handoffText') or ''))
                assert rejected['command'] is None and rejected['automation'] is None
                recording_active = args.replay_resume
                secret_reply(secrets['Scenario One'])
                restored = wait(lambda s: s.get('prompt') == 'Private saved scenario branch' and (s.get(scenario_key) or {}).get('Status') == 'Paused')
                assert restored['dialogCaption'] == 'Scenario  ·  Choose a response' and restored['visiblePrompt'] == restored['prompt']
                if args.timed_replay:
                    assert restored['turnTimer'] == saved_timer
                    continued = wait(lambda s: s.get('turnTimer') != saved_timer)
                    assert continued['prompt'] == restored['prompt']
                    assert int(continued['turnTimer'].split()[2]) < int(saved_timer.split()[2])
                    checks.append({'name': 'private-countdown-continued', 'timer': continued['turnTimer']})
                capture('script-resume')
                assert restored['commandState']['save']['enabled']
                if args.scenario_rules:
                    assert process.pid != original_pid
                    assert checkpoint_parts(save_rules('Hotseat-Loaded.oc2save', 'restored-pending')) == pending_rules
                    assert restored['prompt'] == state['prompt']
                    checks.append({'name': 'combined-rules-cold-pending-world-rng', 'oldPid': original_pid, 'newPid': process.pid})
                if args.joint_tasks: assert restored['automation']['Status'] == 'Ready' and not restored['automation']['CanStart']
                checks.append({'name': 'scenario-task-source-independent-private-resume', 'state': restored})
                # Wait for the private prompt's first frame after authentication.
                time.sleep(.5)
                click(branch_reply, 'choices'); returned = playable('Scenario Two')
                gold = returned['play']['Gold']
                assert returned[scenario_key]['Status'] == 'Paused'
                if args.scenario_rules:
                    assert gold == prefix_gold
                    actor_rules(True, enabled_allowance)
                if args.joint_tasks:
                    wait(lambda s: (s.get('automation') or {}).get('Status') == 'Running')
                    click('script.pause'); wait(lambda s: (s.get('automation') or {}).get('Status') == 'Paused')
                    checks.append({'name': 'joint-player-return-and-independent-pause', 'state': read()})
                click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                accepted_save = root / 'accepted.oc2save'; accepted_save.write_bytes((storage / 'Hotseat-Loaded.oc2save').read_bytes())
                load(accepted_save); choose('resume-hotseat-scenario-scripts', 0); playable('Scenario Two')
                click(pause_scenario)
                completed = wait(lambda s: (s.get(scenario_key) or {}).get('Status') == 'Completed' and (s.get('play') or {}).get('CanAct'))
                assert completed['play']['Gold'] == gold + 13
                if args.scenario_rules: actor_rules(args.scenario_rules == 'keep', final_allowance)
                if args.joint_tasks:
                    assert completed['automation']['Status'] == 'Paused'
                    assert (completed['play']['Rates']['Tax'], completed['play']['Rates']['Science']) == (4, 6)
                checks.append({'name': 'scenario-task-accepted-once', 'state': completed})
                click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                finished = root / 'completed.oc2save'; finished.write_bytes((storage / 'Hotseat-Loaded.oc2save').read_bytes())
                if args.scenario_rules:
                    finished.write_bytes(save_rules('Hotseat-Loaded.oc2save', 'resumed-completed'))
                    assert checkpoint_parts(finished.read_bytes()) == reference_parts
                    checks.append({'name': 'combined-rules-uninterrupted-resumed-world-rng'})
                load(finished); choose('resume-hotseat-scenario-scripts', 0)
                final = playable('Scenario Two'); assert final[scenario_key]['Status'] == 'Completed' and final['play']['Gold'] == gold + 13
                if args.joint_tasks:
                    assert final['automation']['Status'] == 'Paused'
                    click('script.pause')
                    player_done = wait(lambda s: (s.get('automation') or {}).get('Status') == 'Completed')
                    assert player_done[scenario_key]['Status'] == 'Completed'
                    assert (player_done['play']['Rates']['Tax'], player_done['play']['Rates']['Science']) == (3, 5)
                    click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                    joint_finished = root / 'joint-completed.oc2save'; joint_finished.write_bytes((storage / 'Hotseat-Loaded.oc2save').read_bytes())
                    load(joint_finished); choose('resume-hotseat-scenario-scripts', 0)
                    joint = playable('Scenario Two')
                    assert joint['automation']['Status'] == joint[scenario_key]['Status'] == 'Completed'
                    assert joint['play']['Gold'] == gold + 13 and (joint['play']['Rates']['Tax'], joint['play']['Rates']['Science']) == (3, 5)
                    checks.append({'name': 'joint-player-effect-and-terminal-reload', 'state': joint})
                click('end'); next_seat = playable('Scenario One')
                assert next_seat[scenario_key]['Status'] == 'Completed'
                if args.scenario_rules:
                    assert not any(u['Unit']['Type']['Value'] == 33 for u in next_seat['play']['Units'])
                    driver.chord('Shift_L', 'c')
                    wait(lambda s: s.get('findResults'))
                    click('find.open')
                    playable('Scenario One')
                    city_state = wait(lambda s: s.get('cityOpen') and (s.get('productionChoices') or {}).get('Ready'))
                    assert any(o['Id'] == -10 for o in city_state['productionChoices']['Options']) == (args.scenario_rules == 'keep')
                    click('production-tab', 'cityControls')
                    if args.scenario_rules == 'revoke': click('unavailable', 'cityControls')
                    subprocess.run(['import', '-window', str(window), str(args.output) + '.rule-city.png'], check=True, timeout=10)
                    checks.append({'name': 'combined-rules-owned-city-bank-permission', 'state': city_state})
                    click('close', 'cityControls'); wait(lambda s: not s.get('cityOpen'))
                    click('end'); playable('Scenario Two'); actor_rules(args.scenario_rules == 'keep', final_allowance)
                    checks.append({'name': 'combined-rules-two-handoffs', 'state': read()})
                if args.joint_tasks:
                    # CanAct can precede the owner round settling. Starting a new
                    # task requires Game.CanSave, as the initial-seat check does.
                    next_seat = wait(lambda s: (s.get('play') or {}).get('Ruler') == 'Scenario One'
                        and (s.get('automation') or {}).get('Status') == 'Ready' and s['automation']['CanStart'])
                    assert next_seat['automation']['Status'] == 'Ready' and next_seat['automation']['CanStart']
                    click('end'); returned = playable('Scenario Two')
                    assert returned['automation']['Status'] == returned[scenario_key]['Status'] == 'Completed'
                    checks.append({'name': 'joint-seat-status-private-across-two-handoffs', 'state': returned})
                if args.timed_replay:
                    # Keep the actual private report open. Only the native timer
                    # may release this view hold and end the current human turn.
                    click('advisors')
                    report = wait(lambda s: s.get('advisorPrepared') and (s.get('command') or {}).get('Status') == 3)
                    assert report['play']['Ruler'] == 'Scenario Two' and report[scenario_key]['Status'] == 'Completed'
                    time.sleep(1.2)
                    retained = read()
                    assert retained['advisorPrepared'] and retained['play']['Observation']['Revision'] == report['play']['Observation']['Revision']
                    deadline = wait(lambda s: s.get('handoff'), seconds=150)
                    assert deadline['play'] is None and deadline['command'] is None and deadline['cities'] is None
                    assert deadline['automation'] is None and deadline['scenarioAutomation'] is None
                    assert not deadline['mapDrawn'] and not deadline['advisorsOpen'] and not deadline['advisorPrepared'] and not deadline['encyclopediaOpen']
                    subprocess.run(['import', '-window', str(window), str(args.output) + '.timer-handoff.png'], check=True, timeout=10)
                    incoming = playable('Scenario One')
                    assert incoming[scenario_key]['Status'] == 'Completed'
                    checks.append({'name': 'timed-rule-replay-private-report-expiry', 'state': deadline, 'incoming': incoming})
                if args.replay_resume:
                    replay_expected = checkpoint_parts(save_rules('Hotseat-Loaded.oc2save', 'replay-final'))[0]
                checks.append({'name': 'scenario-task-terminal-and-normal-handoff', 'state': next_seat})
                build = json.loads(Path(str(observation) + '.identity.json').read_text()); compiled = validate(build, desktop_automation=True)
                assert all(secret not in json.dumps(checks) for secret in secrets.values())
                driver.close_window(window); assert process.wait(timeout=10) == 0
                if args.replay_resume:
                    credentials = Path(str(args.output) + '.credentials.json').resolve()
                    credentials.write_text(json.dumps(replay_credentials))
                    replay_world = Path(str(args.output) + '.replay.world').resolve()
                    shutil.rmtree(storage)
                    runtime_command = args.adapter[:args.adapter.index(next(a for a in args.adapter if a.endswith('.dll'))) + 1]
                    replay_command = [*runtime_command, '--replay', str(replay_trace), '--output', str(replay_world),
                        '--hotseat-credentials', str(credentials), '--approve-scenario-commands']
                    if args.joint_tasks:
                        denied_world = Path(str(args.output) + '.denied.world').resolve()
                        denied_command = list(replay_command)
                        denied_command[denied_command.index('--output') + 1] = str(denied_world)
                        denied = subprocess.run(denied_command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=120)
                        assert denied.returncode != 0 and not denied_world.exists()
                        assert b'initial player authority approval' in denied.stdout, denied.stdout.decode(errors='replace')
                        checks.append({'name': 'initial-player-replay-authority-requires-consent'})
                        replay_command.append('--approve-player-commands')
                    subprocess.run(replay_command, check=True, stdout=log, stderr=subprocess.STDOUT, timeout=120)
                    assert replay_world.read_bytes() == replay_expected
                    replay_bytes = replay_trace.read_bytes()
                    expected_owners = 4 if args.joint_tasks else 3
                    assert replay_bytes.startswith(b'OC2MULT1') and struct.unpack_from('<i', replay_bytes, 8)[0] == expected_owners
                    checks.append({'name': 'replay-all-accepted-owners', 'owners': expected_owners})
                    if args.timed_replay:
                        timers = timer_replay_summary(replay_bytes)
                        assert len(timers) == expected_owners and all(t['version'] == 34 for t in timers)
                        assert timers[-1]['clockSamples'] > 0 and timers[-1]['schedules'] > 0 and timers[-1]['cancellations'] > 0
                        assert timers[-1]['expiredFrames'] > 0 and timers[-1]['lastSeconds'] > 0 and timers[-1]['lastPending']
                        checks.append({'name': 'timed-rule-replay-all-accepted-owners', 'timers': timers})
                    checks.append({'name': 'native-hotseat-desktop-producer-free-replay', 'credentialPrompts': len(replay_credentials),
                        'traceSha256': identity.sha(replay_trace), 'worldSha256': identity.sha(replay_world), 'storageRemoved': True})
                for path, digest in {**content, **artifacts, **reporting}.items(): assert identity.sha(Path(path)) == digest, path
                print(f'{len(checks)} graphical hotseat scenario task checks passed.', flush=True)
                args.output.write_text(json.dumps({'format': 'openciv2-hotseat-scenario-tasks-desktop/1', 'passed': True, 'identity': build,
                    'checks': checks, 'compiledSources': compiled, 'reportingSources': reporting, 'invokedArtifacts': artifacts,
                    'content': content, 'nativeSources': native_sources, 'command': command, 'resumeCommand': resume_command,
                    'jointTasks': args.joint_tasks, 'scenarioRules': args.scenario_rules, 'replayResume': args.replay_resume, 'timedReplay': args.timed_replay,
                    'ruleTaskSource': rule_task_source() if args.scenario_rules else None,
                    'playerSource': player_source() if args.joint_tasks else None,
                    'playerCommand': player_command}, indent=2))
                return
            started = playable('Scenario Two', forbidden_prompt=entry_message)
            assert started['ready'] and started['play']['Turn'] == second['play']['Turn']
            assert 'Hidden One' not in json.dumps(started)
            if rules:
                assert started['rules']['custom'] and started['rules']['id'] == ('m4a-hook-desktop-pilot' if args.custom_scenario == 'hooks' else 'm4a-terrain-pilot')
                started = wait(lambda s: (s.get('terrainWork') or {}).get('Ready'))
                work = {row['Id']: row for row in started['terrainWork']['Options']}
                assert work[4]['Rejection'] is None
                assert work[10]['Rejection']['RuleIdentity'] == ('airbase-gate' if args.custom_scenario == 'hooks' else 'advance.refrigeration')
                checks.append({'name': 'scenario-custom-terrain-eligibility', 'state': started})
            if args.review_width: time.sleep(.4)
            subprocess.run(['import', '-window', str(window), str(args.output) + '.scenario-play.png'], check=True, timeout=10)
            click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
            scenario_save = storage / ('Hotseat-Scenario.oc2save' if rules else 'Scenario.HOT'); assert scenario_save.is_file()
            Path(str(args.output) + '.scenario' + scenario_save.suffix).write_bytes(scenario_save.read_bytes())
            checks.append({'name': 'hot-scenario-selected-seat-and-save', 'state': started, 'sha256': identity.sha(scenario_save)})
            if rules:
                assert scenario_save.read_bytes().startswith(b'OC2DHT01')
                shutil.rmtree(rules.parent)
            if package:
                image = scenario_save.read_bytes(); assert image[12:20] == b'OC2HOT04'
                auto = root / 'native-auto.oc2save'; auto.write_bytes((storage / 'Hotseat-Sc_Auto.oc2save').read_bytes())
                assert auto.read_bytes().startswith(b'OC2SCN02')
                shutil.rmtree(package.parent)
                load(auto, with_content=True); auto_restored = playable('Scenario Two', forbidden_prompt=entry_message)
                assert auto_restored['rules'] == started['rules']
                checks.append({'name': 'native-package-autosave-without-package-sources', 'state': auto_restored})
            load(scenario_save); restored = playable('Scenario Two', forbidden_prompt=entry_message)
            assert restored['ready'] and restored['play']['Turn'] == started['play']['Turn']
            assert restored['rules'] == started['rules']
            checks.append({'name': 'hot-scenario-save-resumes-without-load-event', 'state': restored})
            if args.native_save:
                before_native = read()
                click('save' if rules else 'save-native')
                native = storage / 'Hotseat-Loaded.oc2save'
                wait(lambda s: s.get('message', '') == 'Saved to ' + str(native))
                assert native.read_bytes().startswith(b'OC2DHT01')
                Path(str(args.output) + '.native.oc2save').write_bytes(native.read_bytes())
                checks.append({'name': 'native-hotseat-save', 'sha256': identity.sha(native)})
                shutil.rmtree(data); shutil.rmtree(scenario_dir); shutil.rmtree(entry_dir)
                corrupt = root / 'corrupt.oc2save'; corrupt.write_bytes(native.read_bytes()[:-1])
                load(corrupt)
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'] and 'Invalid desktop hotseat save' in s.get('message', ''))
                click('return'); playable('Scenario Two')
                checks.append({'name': 'corrupt-native-save-preserves-game'})
                load(native)
                gate = wait(lambda s: s.get('kind') == 'hotseat' and 'Pass the computer to Scenario Two' == s.get('handoff'))
                assert not gate['ready'] and gate['play'] is None and not gate['mapDrawn']
                assert not gate['commandState']['save']['enabled']
                click('cancel-load')
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'])
                click('return'); playable('Scenario Two')
                checks.append({'name': 'cancelled-native-authentication-preserves-game'})
                load(native)
                wait(lambda s: s.get('kind') == 'hotseat' and 'Pass the computer to Scenario Two' == s.get('handoff'))
                secret_reply(secrets['Scenario Two'].lower())
                rejected = wait(lambda s: 'Incorrect password' in (s.get('handoffText') or ''))
                assert rejected['play'] is None and not rejected['mapDrawn'] and not rejected['ready']
                subprocess.run(['import', '-window', str(window), str(args.output) + '.native-private.png'], check=True, timeout=10)
                playable('Scenario Two', forbidden_prompt=entry_message)
                native_restored = wait(lambda s: s.get('kind') == 'hotseat' and s.get('ready')
                                       and (s.get('play') or {}).get('CanAct') and s.get('mapDrawn'))
                assert native_restored['play'] == before_native['play']
                assert native_restored['rules'] == before_native['rules']
                if rules: assert native_restored['terrainWork'] == before_native['terrainWork']
                assert native_restored['cities'] == before_native['cities']
                assert native_restored['selectedUnit'] == before_native['selectedUnit']
                assert native_restored['selectedCity'] == before_native['selectedCity']
                assert native_restored['cursor'] == before_native['cursor']
                assert native_restored['mapDrawn'] and not data.exists()
                if args.review_width and not rules:
                    assert native_restored['mode'] == 'View' and native_restored['play']['ActiveUnit'] is None
                    inspected, = (u for u in native_restored['play']['Units'] if u['Unit']['Position'] == native_restored['cursor'])
                    label = native_restored['inspectedSubject']
                    assert label.startswith(inspected['Name']) and f"HP {inspected['HitPoints']}/{inspected['MaximumHitPoints']}" in label
                    assert f"Moves {inspected['MovesLeft']}" in label and 'Home:' in label
                    if '--assets' in args.adapter:
                        assert native_restored['inspectedArtwork']
                    assert not rejected.get('inspectedSubject') and not rejected['inspectedArtwork']
                subprocess.run(['import', '-window', str(window), str(args.output) + '.native-restored.png'], check=True, timeout=10)
                checks.append({'name': 'native-resume-without-source-files', 'state': native_restored})
                click('save'); wait(lambda s: s.get('message', '') == 'Saved to ' + str(native))
                assert native.read_bytes().startswith(b'OC2DHT01')
                checks.append({'name': 'native-primary-resave'})
                click('end'); incoming = playable('Scenario One', forbidden_prompt=entry_message)
                assert incoming['play']['Ruler'] == 'Scenario One'
                assert incoming['rules'] == before_native['rules']
                checks.append({'name': 'native-restored-next-seat', 'state': incoming})
                copy_content()
            # A complete new candidate replaces the hotseat owner. Its map must
            # be rebound after disposing the outgoing view's shared renderer.
            click('new-game'); wait(lambda s: s.get('kind') == 'new-game-setup')
            enter('directory', str(data)); enter('seed', '99')
            driver.advanced_setup(wait, click)
            click('start'); choose('size', 0); choose('difficulty', 2)
            choose('opponents', 4); choose('barbarians', 0); choose('rules', 0); choose('gender', 0)
            choose('tribe', 0); question('names'); enter('leader', 'Seat Solo'); click('accept'); choose('style', 0)
            question('introduction'); click('accept')
            solo = wait(lambda s: s.get('kind') == 'generated-single-player' and (s.get('play') or {}).get('CanAct') and s.get('mapDrawn'))
            assert solo['play']['Ruler'] == 'Seat Solo' and not solo['cities']['Records']
            assert 'Hidden One' not in json.dumps(solo)
            subprocess.run(['import', '-window', str(window), str(args.output) + '.replacement.png'], check=True, timeout=10)
            checks.append({'name': 'single-player-replacement-rendered', 'state': solo})
            build = json.loads(Path(str(observation) + '.identity.json').read_text()); compiled = validate(build, desktop_automation=args.custom_scenario == 'hooks')
            assert all(secret not in json.dumps(checks) for secret in secrets.values())
            driver.close_window(window); assert process.wait(timeout=10) == 0
            for path, digest in {**content, **artifacts, **reporting}.items(): assert identity.sha(Path(path)) == digest, path
            args.output.write_text(json.dumps({'format': 'openciv2-hotseat-desktop/1', 'passed': True, 'checks': checks,
                'identity': build, 'compiledSources': compiled, 'contentInputs': content,
                'authoredLoadInputs': authored, 'authoredScenarioInputs': authored_entry,
                'authoredRuleSources': rule_sources, 'authoredNativeSources': native_sources, 'reportingInputs': reporting,
                'command': command, 'invokedArtifacts': artifacts}, indent=2) + '\n')
            print(f'{len(checks)} graphical hotseat checks passed.')
        except Exception:
            Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
            if window is not None and process.poll() is None:
                subprocess.run(['import', '-window', str(window), str(args.output) + '.failure.png'], timeout=10)
            raise
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
