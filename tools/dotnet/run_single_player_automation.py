#!/usr/bin/env python3
"""Exercise full-session Lua task lifetime and production policy through isolated X11 input.

The input save and enlarged city fixture are authored integration inputs, not
independent original-game evidence. Run only under run_xvfb.py.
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
    parser.add_argument('--generated', action='store_true', help='Start a generated game for the interaction checks')
    parser.add_argument('--dialogs', action='store_true', help='Exercise authored message, choice, text, wait, cancel and timeout')
    parser.add_argument('--observations', action='store_true', help='Exercise the full-session bounded observation example')
    parser.add_argument('--interaction', action='store_true', help='Exercise a task-owned score interaction and cancellation instead of the production policy')
    parser.add_argument('--spaceship', choices=['human', 'rival'], help='Load an authored ship fixture and exercise the full arrival outcome')
    parser.add_argument('--conquest', choices=['defended', 'undefended'], help='Capture an authored last rival city through normal movement')
    parser.add_argument('--defeat', choices=['defended', 'undefended'], help='Let the actual AI capture the human last city')
    parser.add_argument('--nuclear', choices=['defended', 'undefended', 'defended-sdi', 'undefended-sdi'], help='Deliver a nuclear missile through ordinary movement, with optional SDI')
    parser.add_argument('--continue-after-outcome', action='store_true', help='Continue for another round after spaceship arrival or conquest')
    parser.add_argument('--record-replay', action='store_true', help='Record generated or loaded interaction checks and replay after a settled save')
    parser.add_argument('--record-pending-close', action='store_true', help='Require pending gameplay on close to reject recording export')
    parser.add_argument('--replay-load-location', choices=['outside', 'home', 'nested'], default='outside', help='Placement of a loaded replay source relative to copied home content')
    parser.add_argument('--wizard-load', action='store_true', help='Record a failed load and retry through the setup screen')
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    args = parser.parse_args()
    if (args.observations or args.dialogs) and (args.interaction or args.generated): parser.error('--observations/--dialogs require the loaded-game mode')
    if args.observations and args.dialogs: parser.error('Choose --observations or --dialogs')
    if args.record_pending_close and args.record_replay: parser.error('Choose successful replay or pending-close rejection')
    if args.spaceship and (args.interaction or args.generated or args.dialogs or args.observations or args.record_pending_close): parser.error('--spaceship requires its own loaded-game mode')
    if args.conquest and (args.spaceship or args.interaction or args.generated or args.dialogs or args.observations or args.record_pending_close): parser.error('--conquest requires its own loaded-game mode')
    if args.defeat and (args.conquest or args.spaceship or args.interaction or args.generated or args.dialogs or args.observations or args.record_pending_close or args.continue_after_outcome): parser.error('--defeat requires its own loaded-game mode without continuation')
    if args.nuclear and (args.defeat or args.conquest or args.spaceship or args.interaction or args.generated or args.dialogs or args.observations or args.record_pending_close or args.continue_after_outcome): parser.error('--nuclear requires its own loaded-game mode')
    if args.continue_after_outcome and not (args.spaceship or args.conquest): parser.error('--continue-after-outcome requires --spaceship or --conquest')
    if args.record_pending_close and not args.interaction: parser.error('Pending-close checks require interaction mode')
    if args.record_replay and (args.observations or args.dialogs): parser.error('Replay checks require policy, interaction or outcome mode')
    if args.wizard_load and (args.generated or not args.record_replay): parser.error('--wizard-load requires loaded --record-replay')
    if args.generated and not args.interaction: parser.error('--generated requires --interaction')
    args.output.parent.mkdir(parents=True, exist_ok=True)
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    inputs = {str(p.resolve()): identity.sha(p) for p in args.content.iterdir() if p.is_file() and p.name.lower() in leaves}
    inputs[str(args.save.resolve())] = identity.sha(args.save)
    artifacts = {str(p.resolve()): identity.sha(p) for parent in [Path(args.adapter[-1]).resolve().parent, args.probe.resolve().parent]
                 for p in parent.rglob('*') if p.is_file() and p.suffix != '.pdb'}
    reporting = {str(p.relative_to(identity.ROOT)): identity.sha(p) for p in (identity.ROOT / 'tools/dotnet').glob('*.py')}
    script = identity.ROOT / ('examples/automation/choose-plan.lua' if args.dialogs else 'examples/automation/inspect-player.lua' if args.observations else 'examples/automation/next-production.lua')
    inputs[str(script)] = identity.sha(script)
    checks = []
    with tempfile.TemporaryDirectory(prefix='oc2-city-input-') as directory, open(str(args.output) + '.log', 'w') as log:
        root = Path(directory); observation = root / 'state.json'; fixture = root / 'city.SAV'
        fixture_command = ['dotnet', str(args.probe), '--desktop-city-management', str(args.save), str(fixture)]
        if args.spaceship:
            fixture_command = ['dotnet', str(args.probe), '--desktop-spaceship', str(args.save), str(fixture), args.spaceship]
        if args.conquest:
            fixture_command = ['dotnet', str(args.probe), '--desktop-conquest', str(args.save), str(fixture), args.conquest]
        if args.defeat:
            fixture_command = ['dotnet', str(args.probe), '--desktop-defeat', str(args.save), str(fixture), args.defeat]
        if args.nuclear:
            fixture_command = ['dotnet', str(args.probe), '--desktop-nuclear', str(args.save), str(fixture), args.nuclear]
        if not args.generated:
            subprocess.run(fixture_command, check=True, stdout=log, stderr=subprocess.STDOUT)
        fixture_hash = None if args.generated else identity.sha(fixture)
        if args.generated: fixture_command = None
        if args.interaction:
            script = root / 'pending.lua'
            script.write_text("local c = game.command('civilization.score')\nwhile c.status == 'Pending' or c.status == 'AwaitingInteraction' do\n game.wait(); c = game.result(c.id)\nend\nassert(c.status == 'Completed', c.code)\ngame.log('Score acknowledged')\n")
            inputs[str(script)] = identity.sha(script)
        recording = args.record_replay or args.record_pending_close
        capture_inputs = {}
        content_directory = args.content.resolve()
        if recording and not args.generated:
            content_directory = root / 'content'; content_directory.mkdir()
            for original in args.content.iterdir():
                if original.is_file() and original.name.lower() in leaves:
                    (content_directory / original.name).write_bytes(original.read_bytes())
            destination = content_directory if args.replay_load_location == 'home' else content_directory / 'selected' if args.replay_load_location == 'nested' else root / 'selected'
            destination.mkdir(exist_ok=True)
            fixture = fixture.rename(destination / 'city.SAV')
            if args.replay_load_location != 'home':
                rules = next(p for p in content_directory.iterdir() if p.name.lower() == 'rules.txt')
                (destination / 'RULES.TXT').write_bytes(rules.read_bytes())
                # Actual F06 must select the valid save-relative rules, not this invalid fallback.
                rules.write_bytes(b'Authored invalid home rules; selected rules must win.\r\n')
            capture_inputs = {str(p): identity.sha(p) for directory in {content_directory, destination} for p in directory.iterdir() if p.is_file()}
        mode = ['--game', 'generated', '--classic-content', str(args.content.resolve()), '--seed', '99', '--world-size', '0', '--opponents', '2', '--barbarians', '0'] if args.generated else ['--game', 'loaded', '--classic-content', str(content_directory), '--load-save', str(fixture), '--seed', '99'] if recording and not args.wizard_load else ['--game', 'new']
        capsule = root / 'game.oc2replay'
        command = [*args.adapter, '--script', str(script), *(['--record', str(capsule)] if args.record_replay or args.record_pending_close else []), *mode, '--observe', str(observation), '--storage-directory', str(root / 'storage'),
                   '--renderer-settings', str(root / 'renderer.json')]
        process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT); driver = X11()
        try:
            def read():
                try: return json.loads(observation.read_text())
                except (FileNotFoundError, json.JSONDecodeError): return {}

            def wait(test, seconds=45):
                deadline = time.monotonic() + seconds
                while time.monotonic() < deadline:
                    if process.poll() is not None: raise RuntimeError('Desktop exited: ' + str(process.returncode))
                    state = read()
                    if test(state): return state
                    time.sleep(.03)
                raise RuntimeError('City desktop timeout; see failure.json')

            wait(lambda s: (s.get('play') or {}).get('CanAct') if args.generated or recording and not args.wizard_load else s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('load'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned desktop window')
            driver.wait_placement(window)

            def click(name, group='controls'):
                if group == 'controls' and driver.play_surface(window, read, wait, name): return
                previous = None; since = time.monotonic()
                def stable(state):
                    nonlocal previous, since
                    box = state.get(group, {}).get(name)
                    if box != previous: previous = box; since = time.monotonic()
                    return box and box.get('enabled') and box['height'] > 0 and time.monotonic() - since > .12
                state = wait(stable); driver.click(window, state[group][name])

            def enter(name, value, group='controls'):
                click(name, group); driver.chord('Control_L', 'a')
                for char in value:
                    if char == '_': driver.chord('Shift_L', 'minus')
                    elif char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))

            def report(state): return (state.get('city') or {}).get('City') or {}
            def ready(state):
                return state.get('cityOpen') and (state.get('play') or {}).get('CanAct') and (state.get('cityControls', {}).get('refresh') or {}).get('enabled') and (state.get('cityControls', {}).get('refresh') or {}).get('height', 0) > 0
            def spec(state): return ((state.get('command') or {}).get('Interaction') or {}).get('Spec')
            def reply(value): click(str(value), 'choices')
            def task(state): return state.get('automation') or {}
            def task_is(value): return lambda s: task(s).get('Status') == value
            def note(name, state=None): checks.append({'name': name, 'state': state or read()})
            def load(replacement=False):
                if not replacement and (args.generated or recording and not args.wizard_load): return wait(lambda s: s.get('ready') and (s.get('play') or {}).get('CanAct'))
                enter('directory', str(content_directory)); enter('load-path', str(fixture.resolve())); click('load')
                return wait(lambda s: s.get('ready') and (s.get('play') or {}).get('CanAct'))
            if args.wizard_load:
                enter('directory', str(content_directory)); enter('load-path', str(root / 'missing.SAV')); click('load')
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy') and 'Could not start' in s.get('message', ''))
                note('failed-recorded-load-retry')
            state = load(); note('full-session-ready', state)
            assert task(state)['Status'] == 'Ready'
            if args.dialogs:
                click('script.start')
                state = wait(lambda s: spec(s) and spec(s)['Prompt'] == 'Choose a plan for the next turn.')
                note('authored-message-visible', state)
                # Exceed the worker's five-second exchange deadline while the human thinks.
                time.sleep(6)
                state = read(); assert task(state)['Status'] == 'Running' and spec(state)
                note('human-wait-does-not-time-out-worker', state)
                reply(0); wait(lambda s: spec(s) and spec(s)['Prompt'] == 'Choose your plan')
                click('script.pause'); wait(task_is('Paused'))
                state = read(); assert state.get('textInput')
                driver.click(window, state['textInput']); driver.chord('Control_L', 'a')
                for char in 'Harbors':
                    if char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key(char)
                subprocess.run(['import', '-window', str(window), str(args.output) + '.dialog.png'], check=True, timeout=10)
                reply(1); state = wait(lambda s: not spec(s)); assert task(state)['Status'] == 'Paused'
                note('frontend-choice-and-text-while-paused', state)
                click('script.pause')
                wait(lambda s: spec(s) and spec(s)['Prompt'] == 'This reminder expires automatically')
                state = wait(lambda s: task(s).get('Status') in ['Completed', 'Failed'])
                assert task(state)['Status'] == 'Completed', task(state)
                assert task(state)['Detail'] == 'Selected improve: Harbors\nReminder default recorded', task(state)
                assert state['play']['CanAct']; note('deadline-default-resumes-task', state)
                subprocess.run(['import', '-window', str(window), str(args.output) + '.png'], check=True, timeout=10)
                click('script.start'); wait(lambda s: spec(s) is not None)
                click('script.cancel'); state = wait(lambda s: task(s)['Status'] == 'Cancelled' and not spec(s) and s['play']['CanAct'])
                note('task-cancel-clears-authored-message', state)
                click('script.start'); wait(lambda s: spec(s) is not None); note('close-during-authored-message')
            elif args.observations:
                click('script.start')
                state = wait(lambda s: task(s).get('Status') in ['Completed', 'Failed'], seconds=90)
                assert task(state)['Status'] == 'Completed', task(state)
                for expected in ['Player, unit, city, map and notice queries are pure', 'Prepared city sections and stale-page detection passed', 'All nine prepared advisor queries passed']:
                    assert expected in task(state)['Detail'], task(state)
                    note(expected, state)
                assert state['play']['CanAct']
                subprocess.run(['import', '-window', str(window), str(args.output) + '.png'], check=True, timeout=10)
            elif args.nuclear:
                assert len(state['play']['Units']) == 1 and state['play']['Units'][0]['Unit']['Type']['Value'] == 45
                previous_command = state['command']['Correlation']['Command']; click('move.1')
                wait(lambda s: s.get('command') and s['command']['Correlation']['Command'] != previous_command)
                headings = []
                for _ in range(256):
                    state = wait(lambda s: spec(s) or s.get('play') and (s['play']['CanAct'] or s['play']['Stopped']), seconds=90)
                    if not spec(state): break
                    question = spec(state); heading = question['Prompt'].split('\n')[0]; headings.append(heading)
                    selected = 1 if heading.startswith('Attack the ') else question.get('DefaultChoice')
                    previous = state['command']['Interaction']['Id']; reply(question['Choices'][0] if selected is None else selected)
                    wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != previous)
                else: raise RuntimeError('Nuclear delivery did not settle')
                assert state['command']['Status'] == 3 and state['play']['CanAct'] and not state['play']['Stopped'], state['command']
                assert not state['play']['Units'] and len(state['cities']['Records']) == 1
                note('nuclear-delivery-settled', state)
                checks.append({'name': 'nuclear-delivery-decisions', 'headings': headings, 'mode': args.nuclear})
                click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                Path(str(args.output) + '.SAV').write_bytes((root / 'storage' / 'Loaded.SAV').read_bytes())
                note('settled-nuclear-save')
                # Semantic observations can precede the X11 painted frame. Capture
                # after the settled save and allow that final frame to present.
                time.sleep(.25)
                subprocess.run(['import', '-window', str(window), str(args.output) + '.png'], check=True, timeout=10)
            elif args.defeat:
                headings = []
                for turn in range(8):
                    previous_command = state['command']['Correlation']['Command']; click('end')
                    wait(lambda s: s.get('command') and s['command']['Correlation']['Command'] != previous_command)
                    for _ in range(256):
                        state = wait(lambda s: spec(s) or s.get('play') and (s['play']['CanAct'] or s['play']['Stopped']), seconds=90)
                        if not spec(state): break
                        question = spec(state); heading = question['Prompt'].split('\n')[0]; headings.append(heading)
                        assert heading != 'Keep playing?', question
                        selected = 1 if heading.startswith('Receive an emissary') else question.get('DefaultChoice')
                        previous = state['command']['Interaction']['Id']; reply(question['Choices'][0] if selected is None else selected)
                        wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != previous)
                    else: raise RuntimeError('AI defeat command did not settle')
                    note('ai-turn-' + str(turn + 1), state)
                    if state['play']['Stopped']: break
                assert state['play']['Stopped'] and not state['play']['InputRequired'], state['play']
                defeat = headings.index('Defeat')
                assert headings[defeat:] == ['Defeat', 'Power history', 'Civilization score', 'Civilization rating', 'Hall of Fame'], headings
                assert state['command']['Status'] == 3 and not state['cities']['Records'], state['command']
                checks.append({'name': 'ai-defeat-presentation-order', 'headings': headings})
                click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                Path(str(args.output) + '.SAV').write_bytes((root / 'storage' / 'Loaded.SAV').read_bytes())
                note('settled-defeat-save')
            elif args.conquest:
                headings = []; ended = False
                for action in range(3):
                    previous_command = state['command']['Correlation']['Command']; click('move.1')
                    wait(lambda s: s.get('command') and s['command']['Correlation']['Command'] != previous_command)
                    for _ in range(256):
                        state = wait(lambda s: spec(s) or s.get('play') and (s['play']['CanAct'] or s['play']['Stopped']), seconds=90)
                        if not spec(state): break
                        question = spec(state); heading = question['Prompt'].split('\n')[0]; headings.append(heading)
                        if heading == 'Keep playing?':
                            ended = True; selected = int(args.continue_after_outcome)
                        elif heading.startswith('Attack the '): selected = 1
                        elif heading.startswith('Receive an emissary'): selected = 0
                        else:
                            selected = question.get('DefaultChoice')
                            if selected is None: selected = question['Choices'][0]
                        previous = state['command']['Interaction']['Id']; reply(selected)
                        wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != previous)
                    else: raise RuntimeError('Conquest command did not settle')
                    note('capture-action-' + str(action + 1), state)
                    if ended: break
                assert ended and 'Conquered civilizations' in headings, headings
                endings = ['Power history', 'Civilization score', 'Civilization rating', 'Hall of Fame', 'Keep playing?']
                history = headings.index('Power history'); assert headings[history:history + 5] == endings, headings
                assert state['command']['Status'] == 3 and state['play']['Stopped'] == (not args.continue_after_outcome), state['command']
                assert len(state['cities']['Records']) == 2, state['cities']
                note('conquest-continued' if args.continue_after_outcome else 'conquest-stopped', state)
                checks.append({'name': 'conquest-presentation-order', 'headings': headings})
                if args.continue_after_outcome:
                    rounds = state['play']['CompletedRounds']; click('end')
                    for _ in range(256):
                        state = wait(lambda s: spec(s) or s['play']['CanAct'] and s['play']['CompletedRounds'] > rounds, seconds=90)
                        if not spec(state): break
                        question = spec(state); assert question['Prompt'].split('\n')[0] not in endings, question
                        selected = question.get('DefaultChoice')
                        previous = state['command']['Interaction']['Id']; reply(question['Choices'][0] if selected is None else selected)
                        wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != previous)
                    else: raise RuntimeError('Post-conquest round did not settle')
                    assert not state['play']['Stopped']; note('post-conquest-round', state)
                click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                Path(str(args.output) + '.SAV').write_bytes((root / 'storage' / 'Loaded.SAV').read_bytes())
                note('settled-conquest-save')
            elif args.spaceship:
                def next_reply(value):
                    previous = read()['command']['Interaction']['Id']; reply(value)
                    return wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != previous)

                if args.spaceship == 'human':
                    for attempt in [0, 1]:
                        click('spaceship.view'); state = wait(lambda s: spec(s) and spec(s)['Prompt'] == 'View a spaceship')
                        owner = next(choice for choice in spec(state)['Choices'] if choice > 0)
                        state = next_reply(owner)
                        assert 1 in spec(state)['Choices'], spec(state)
                        assert 'Flight time: 15.6 years' in spec(state)['Prompt'], spec(state)
                        state = next_reply(1)
                        assert spec(state)['Prompt'] == 'Launch spaceship?\nSuccess probability: 100%', spec(state)
                        next_reply(attempt)
                        state = wait(lambda s: not spec(s) and s['play']['CanAct'])
                        effects = state['command']['Committed']
                        assert sum(effect['Name'] == 'spaceship.launched' for effect in effects) == attempt, effects
                        note('launch-accepted' if attempt else 'launch-declined', state)
                endings = ['Power history', 'Civilization score', 'Civilization rating', 'Hall of Fame', 'Keep playing?']
                headings = []; finished = False
                for _ in range(64):
                    rounds = read()['play']['CompletedRounds']; click('end')
                    for _ in range(256):
                        state = wait(lambda s: spec(s) or s.get('play') and (s['play']['Stopped'] or s['play']['CanAct'] and s['play']['CompletedRounds'] > rounds), seconds=90)
                        if not spec(state): break
                        question = spec(state); heading = question['Prompt'].split('\n')[0]; headings.append(heading)
                        if heading == 'Keep playing?':
                            assert not finished, 'Outcome repeated after continuation'
                            finished = True; selected = int(args.continue_after_outcome)
                            subprocess.run(['import', '-window', str(window), str(args.output) + '.ending.png'], check=True, timeout=10)
                        else:
                            selected = question.get('DefaultChoice')
                            if selected is None: selected = question['Choices'][0]
                        next_reply(selected)
                    else: raise RuntimeError('Spaceship round did not settle')
                    assert (state.get('command') or {}).get('Status') == 3, state.get('command')
                    note('spaceship-round', state)
                    if finished: break
                assert finished, headings
                assert ('Arrival at Alpha Centauri' if args.spaceship == 'human' else 'Another civilization reaches Alpha Centauri') in headings, headings
                history = headings.index('Power history'); assert headings[history:history + 5] == endings, headings
                assert state['play']['Stopped'] == (not args.continue_after_outcome), state['play']
                note('spaceship-ending-continued' if args.continue_after_outcome else 'spaceship-ending-stopped', state)
                if args.continue_after_outcome:
                    rounds = state['play']['CompletedRounds']; click('end')
                    for _ in range(256):
                        state = wait(lambda s: spec(s) or s['play']['CanAct'] and s['play']['CompletedRounds'] > rounds, seconds=90)
                        if not spec(state): break
                        question = spec(state)
                        assert question['Prompt'].split('\n')[0] not in endings, question
                        selected = question.get('DefaultChoice')
                        next_reply(question['Choices'][0] if selected is None else selected)
                    else: raise RuntimeError('Continued round did not settle')
                    assert not state['play']['Stopped']
                    note('continued-round-without-repeated-ending', state)
                click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                Path(str(args.output) + '.SAV').write_bytes((root / 'storage' / 'Loaded.SAV').read_bytes())
                note('settled-spaceship-save')
                stored = {p.name: identity.sha(p) for p in (root / 'storage').iterdir() if p.is_file()}
                assert 'HALLFAME.DAT' in stored, stored
                # A next-year rival ending stops before the first resumed human upkeep.
                assert any(name.endswith('_Auto.SAV') for name in stored) == (args.spaceship == 'human' or args.continue_after_outcome), stored
                checks.append({'name': 'spaceship-output-storage', 'files': stored})
                checks.append({'name': 'spaceship-presentation-order', 'headings': headings})
            elif args.interaction:
                click('script.start')
                state = wait(lambda s: spec(s) and spec(s)['Prompt'].startswith('Civilization score'))
                note('task-owned-score-interaction', state)
                click('script.pause'); state = wait(task_is('Paused'))
                assert spec(state) and state['commandState']['script.cancel']['enabled']
                note('pause-with-visible-interaction', state)
                click('script.cancel'); state = wait(lambda s: task(s).get('Status') == 'Cancelled' and not spec(s) and s['play']['CanAct'])
                note('cancel-unwinds-interaction', state)
                click('script.start'); wait(lambda s: spec(s) and spec(s)['Prompt'].startswith('Civilization score'))
                reply(0)
                state = wait(lambda s: task(s).get('Status') in ['Completed', 'Failed'])
                assert task(state)['Status'] == 'Completed' and task(state)['Detail'] == 'Score acknowledged', task(state)
                note('frontend-replies-to-task-command', state)
                if args.record_replay:
                    click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                    Path(str(args.output) + '.SAV').write_bytes((root / 'storage' / ('Generated.SAV' if args.generated else 'Loaded.SAV')).read_bytes())
                    note('settled-save-for-replay')
                else:
                    click('script.start'); wait(lambda s: spec(s) is not None)
                    note('close-during-task-interaction')
            else:
                click('script.start'); wait(task_is('Running'))
                click('script.pause'); state = wait(task_is('Paused')); note('pause-waiting-policy', state)
                click('new-game'); wait(lambda s: s.get('kind') == 'new-game-setup')
                time.sleep(.3); click('return'); state = wait(task_is('Paused')); note('setup-return-retains-task', state)
                click('script.pause'); wait(task_is('Running')); click('script.cancel')
                state = wait(task_is('Cancelled')); note('cancel-waiting-policy', state)
                click('script.start'); wait(task_is('Running')); click('script.pause'); wait(task_is('Paused'))
                # Buy a real build, then leave the task paused while the human/AI round commits it.
                click('cities'); driver.key('Down'); driver.key('Return'); wait(ready)
                click('production-tab', 'cityControls'); click('production', 'cityControls')
                state = wait(lambda s: spec(s) and spec(s)['Prompt'].startswith('Choose production'))
                produced = next(item for item in spec(state)['Choices'] if item >= 0 and item != 0); reply(produced)
                state = wait(lambda s: ready(s) or spec(s) and spec(s)['Prompt'].startswith('Change '))
                if spec(state): reply(1)
                wait(ready); click('buy', 'cityControls'); wait(lambda s: spec(s) and 1 in spec(s)['Choices']); reply(1)
                state = wait(ready); assert report(state)['Production']['Stock'] >= report(state)['Production']['Cost']
                click('close', 'cityControls'); wait(lambda s: not s.get('cityOpen'))
                rounds = read()['play']['CompletedRounds']; click('end')
                for _ in range(100):
                    state = wait(lambda s: spec(s) or (s.get('play') or {}).get('CanAct') and s['play']['CompletedRounds'] > rounds)
                    if not spec(state): break
                    question = spec(state); selected = question.get('DefaultChoice')
                    if selected is None: selected = question['Choices'][0]
                    interaction = state['command']['Interaction']['Id']; reply(selected)
                    wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != interaction)
                else: raise RuntimeError('Round did not settle')
                assert task(state)['Status'] == 'Paused'; note('paused-task-does-not-block-round', state)
                click('script.pause')
                state = wait(lambda s: task(s).get('Status') in ['Completed', 'Failed'], seconds=60)
                assert task(state)['Status'] == 'Completed', task(state)
                assert task(state)['Detail'].startswith('Selected '), task(state)
                note('actual-production-policy-completed', state)
                click('city.manage'); state = wait(ready)
                assert report(state)['Production']['Item'] != produced
                note('policy-changed-production', state)
                subprocess.run(['import', '-window', str(window), str(args.output) + '.png'], check=True, timeout=10)
                click('close', 'cityControls'); click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                saved = root / 'storage' / 'Loaded.SAV'; Path(str(args.output) + '.SAV').write_bytes(saved.read_bytes())
                note('settled-save')
                # A failed candidate cannot discard the existing task; a successful replacement must.
                click('script.start'); wait(task_is('Running')); click('script.pause'); wait(task_is('Paused'))
                old_runtime = read()['play']['Observation']['Runtime']
                click('new-game'); wait(lambda s: s.get('kind') == 'new-game-setup')
                enter('directory', str(args.content.resolve())); enter('load-path', str(root / 'missing.SAV')); click('load')
                wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('message'))
                click('return'); state = wait(task_is('Paused')); assert state['play']['Observation']['Runtime'] == old_runtime
                note('failed-load-retains-task', state)
                click('new-game'); wait(lambda s: s.get('kind') == 'new-game-setup'); state = load(replacement=True)
                assert task(state)['Status'] == 'Ready' and state['play']['Observation']['Runtime'] != old_runtime
                note('successful-load-replaces-task', state)
                click('script.start'); wait(task_is('Running')); note('replacement-task-started')
                if args.record_replay:
                    click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                    Path(str(args.output) + '.SAV').write_bytes((root / 'storage' / 'Loaded.SAV').read_bytes())
                    note('replacement-settled-save-for-replay')
            build = json.loads(Path(str(observation) + '.identity.json').read_text()); compiled = validate(build, desktop_automation=True)
            driver.close_window(window)
            exit_code = process.wait(timeout=10)
            assert exit_code == (2 if args.record_pending_close else 0), exit_code
            checks.append({'name': 'close-running-task', 'exitCode': exit_code})
            if args.record_pending_close:
                assert not capsule.exists(), 'Pending gameplay produced a successful recording'
                assert 'Replay recording was not completed' in Path(str(args.output) + '.log').read_text()
                checks.append({'name': 'pending-gameplay-invalidates-export'})
            if args.record_replay:
                if not (args.interaction or args.spaceship or args.conquest or args.defeat or args.nuclear):
                    import struct
                    sequence = capsule.read_bytes()
                    assert sequence[:8] == b'OC2MULT1' and struct.unpack_from('<i', sequence, 8)[0] == 2
                    note('two-accepted-owners-recorded')
                retained = Path(str(args.output) + '.oc2replay'); retained.write_bytes(capsule.read_bytes())
                (root / 'storage').rename(root / 'original-storage')
                if not args.generated:
                    assert all(identity.sha(Path(p)) == digest for p, digest in capture_inputs.items())
                    content_directory.rename(root / 'original-content')
                    if args.replay_load_location == 'outside': (root / 'selected').rename(root / 'original-selected')
                replayed = root / 'replayed.SAV'
                subprocess.run([*args.adapter, '--replay', str(retained), '--output', str(replayed)], check=True, stdout=log, stderr=subprocess.STDOUT, timeout=120)
                if replayed.read_bytes() != Path(str(args.output) + '.SAV').read_bytes(): raise RuntimeError('Replayed script/manual save differs')
                if (root / 'storage').exists() or not args.generated and (content_directory.exists() or fixture.exists()): raise RuntimeError('Replay touched original inputs/storage')
                checks.append({'name': 'nuclear-input-replay' if args.nuclear else 'defeat-input-replay' if args.defeat else 'conquest-input-replay' if args.conquest else 'spaceship-input-replay' if args.spaceship else 'script-input-replay-without-lua', 'capsuleSha256': identity.sha(retained), 'saveSha256': identity.sha(replayed)})

            if any(identity.sha(Path(p)) != h for p, h in {**inputs, **artifacts}.items()) or any(identity.sha(identity.ROOT / p) != h for p, h in reporting.items()):
                raise RuntimeError('Inputs changed during run')
            args.output.write_text(json.dumps({'format': 'openciv2-single-player-automation-desktop/1', 'checks': checks, 'identity': build,
                'compiledSources': compiled, 'inputs': inputs, 'recordingInputs': capture_inputs, 'replayLoadLocation': args.replay_load_location if recording and not args.generated else None, 'fixtureCommand': fixture_command, 'fixtureSha256': fixture_hash,
                'command': command, 'reportingSources': reporting, 'invokedArtifacts': artifacts}, indent=2) + '\n')
            print(f'{len(checks)} single-player automation checks passed.')
        except BaseException:
            Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
            if process.poll() is None:
                subprocess.run(['import', '-window', str(window), str(args.output) + '.failure.png'], timeout=10)
            raise
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
