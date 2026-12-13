#!/usr/bin/env python3
"""Actual desktop per-seat Lua task privacy, suspension and game replacement.

Uses original text data and an explicitly authored player script. Results are
implementation regressions, not independent original-game observations.
"""
import argparse
import json
from pathlib import Path
import shutil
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
    parser.add_argument('--steps', action='store_true', help='Exercise explicit player steps instead of coroutine scripts')
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    parser.add_argument('--dialog', action='store_true', help='Cold-resume a paused private player-step dialog')
    args = parser.parse_args()
    if args.dialog and not args.steps: parser.error('--dialog requires --steps')
    args.output.parent.mkdir(parents=True, exist_ok=True)
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    content = {str(p.resolve()): identity.sha(p) for p in args.content.iterdir() if p.is_file() and p.name.lower() in leaves}
    entrypoint = next(Path(arg).resolve() for arg in args.adapter if arg.endswith('.dll') and Path(arg).is_file())
    artifacts = {str(p.resolve()): identity.sha(p) for p in entrypoint.parent.rglob('*')
                 if p.is_file() and p.suffix != '.pdb'}
    reporting = {str(p): identity.sha(p) for p in [Path(__file__).resolve(),
        *[identity.ROOT / 'tools/dotnet' / name for name in ('run_application_native.py',
          'run_application.py', 'write_identity.py', 'run_xwayland_virtual.py')]]}
    checks = []
    save_control = 'save' if args.steps else 'save-native'
    with tempfile.TemporaryDirectory(prefix='oc2-hotseat-scripts-') as temporary, open(str(args.output) + '.log', 'w') as log:
        root = Path(temporary); data = root / 'content'; data.mkdir(); storage = root / 'storage'
        for path in content: shutil.copy2(path, data / Path(path).name)
        script_source = """local who=game.status().ruler
assert(who=='Script One' or who=='Script Two')
game.log('private:'..who)
local turn=game.command('turn.end')
while turn.status=='Pending' do game.wait(); turn=game.result(turn.id) end
assert(turn.status=='Completed')
game.log('returned:'..who)
while true do game.wait() end
"""
        if args.steps:
            script_source = """return function(s)
  local who=game.status().ruler
  assert(who=='Script One' or who=='Script Two')
  if s.phase=='start' then
    return {next='returned',data={who=who},command='turn.end'}
  end
  assert(who==s.data.who)
  if s.phase=='returned' then
    assert(s.previous.status=='Completed')
    local rates=who=='Script One' and 'tax=4 science=4' or 'tax=3 science=5'
    return {next='applied',data=s.data,command='civilization.rates '..rates}
  end
  if s.phase=='applied' then assert(s.previous.status=='Completed') end
  return {next='idle',data=s.data}
end
"""
        if args.dialog:
            dialog = {'version': 1, 'kind': 'choose', 'prompt': 'Archived private choice',
                      'options': [{'id': 'go', 'label': 'Go'}]}
            request = 'ui.dialog spec=' + json.dumps(json.dumps(dialog, separators=(',', ':')))
            script_source = "return function(s) if s.phase=='start' then return {next='rates',data={},command=" + json.dumps(request) + "} end " + """if s.phase=='rates' then
              assert(s.previous.result.choice=='go')
              return {next='done',data={chosen=true},command='civilization.rates tax=4 science=4'}
            end
            assert(s.previous.status=='Completed' and s.data.chosen)
            return {done=true,data=s.data} end
"""
        script = root / 'seat.lua'; script.write_text(script_source)
        observation = root / 'state.json'
        command = [*args.adapter, '--script', str(script), *(['--steps', '1'] if args.steps else []), '--game', 'new',
                   '--observe', str(observation), '--storage-directory', str(storage),
                   '--renderer-settings', str(root / 'renderer.json')]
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
                raise RuntimeError('Hotseat script UI timeout')

            wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned native window')
            driver.wait_placement(window)

            def click(name, group='controls'):
                if group == 'controls' and name in (read().get('menu') or {}):
                    # After a private handoff the toolbar first becomes visible,
                    # then takes its final layout above the map.
                    time.sleep(.35)
                if group == 'controls' and driver.play_surface(window, read, wait, name): return
                last = None; since = time.monotonic()
                def stable(s):
                    nonlocal last, since
                    box = s.get(group, {}).get(name)
                    if box != last: last = box; since = time.monotonic()
                    return box and box['enabled'] and box['height'] > 0 and time.monotonic() - since >= .12
                driver.click(window, wait(stable)[group][name])

            def enter(name, value):
                if name in ('directory', 'seed', 'load-path', 'gameplay-path'): driver.advanced_setup(wait, click)
                click(name); driver.chord('Control_L', 'a')
                if not value: driver.key('BackSpace')
                for char in value:
                    if char == '_': driver.chord('Shift_L', 'minus')
                    elif char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))

            def question(name):
                return wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'] == name
                            and (s.get('controls', {}).get('accept') or {}).get('height', 0) > 0)

            def choose(name, value):
                state = question(name)
                index = next(i for i, row in enumerate(state['prompt']['Options']) if row['Id'] == value)
                driver.select_setup_option(click, state['prompt'], index)
                click('accept')

            cold_password = False
            secrets = {}

            def secret(value):
                for field in ('password', 'confirmation'):
                    if field not in read()['handoffControls']: continue
                    click(field, 'handoffControls'); driver.chord('Control_L', 'a')
                    for char in value:
                        if char.isupper(): driver.chord('Shift_L', char.lower())
                        else: driver.key(char)
                assert value not in json.dumps(read())
                click('continue', 'handoffControls')

            def playable(name):
                nonlocal cold_password
                for _ in range(50):
                    state = wait(lambda s: s.get('kind') == 'hotseat' and (
                        (s.get('handoff') and ((s.get('handoffControls') or {}).get('continue') or 'ended' in s['handoff']))
                        or ((s.get('play') or {}).get('CanAct') and s['play']['Ruler'] == name) or s.get('choices')))
                    if state.get('handoff'):
                        assert state['play'] is None and state['cities'] is None and not state['mapDrawn']
                        assert state['automation'] is None
                        assert all(not state['controls'].get(key) for key in ('script.start', 'script.pause', 'script.cancel', 'input'))
                        if 'ended' in state['handoff']: raise RuntimeError(state['handoffText'])
                        old = (state['handoff'], state['handoffText'])
                        if 'password' in (state.get('handoffControls') or {}):
                            if cold_password:
                                secret('WrongSecret')
                                rejected = wait(lambda s: 'Incorrect password' in (s.get('handoffText') or ''))
                                assert rejected['play'] is None and rejected['automation'] is None and not rejected['mapDrawn']
                                checks.append({'name': 'cold-load-wrong-password-keeps-tasks-private'})
                                cold_password = False
                                old = (rejected['handoff'], rejected['handoffText'])
                            secret(secrets[name])
                        else: click('continue', 'handoffControls')
                        wait(lambda s: (s.get('handoff'), s.get('handoffText')) != old)
                    elif (state.get('play') or {}).get('CanAct'):
                        assert state['play']['Ruler'] == name
                        return state
                    else:
                        interaction = state['command']['Interaction']; spec = interaction['Spec']
                        choice = spec['DefaultChoice'] if spec['DefaultChoice'] is not None else spec['Choices'][0]
                        previous = None; since = time.monotonic()
                        def decision_ready(current):
                            nonlocal previous, since
                            if current.get('handoff') or ((current.get('command') or {}).get('Interaction') or {}).get('Id') != interaction['Id']:
                                return True
                            box = current.get('choices', {}).get(str(choice))
                            if box != previous: previous = box; since = time.monotonic()
                            return box and box['enabled'] and box['height'] > 0 and time.monotonic() - since >= .12
                        current = wait(decision_ready)
                        if current.get('handoff') or ((current.get('command') or {}).get('Interaction') or {}).get('Id') != interaction['Id']:
                            continue
                        driver.click(window, current['choices'][str(choice)])
                        wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != interaction['Id'])
                raise RuntimeError('Custom hotseat startup exceeded its decision budget')

            def load(path, directory, seed='123', selected=''):
                click('new-game'); wait(lambda s: s.get('kind') == 'new-game-setup')
                enter('directory', directory); enter('seed', seed); enter('gameplay-path', selected)
                enter('load-path', str(path)); click('hotseat'); click('load')

            def task(status, ruler, contains=None):
                returned = args.steps and contains is not None
                if args.steps: contains = None
                state = wait(lambda s: s.get('kind') == 'hotseat' and (s.get('play') or {}).get('Ruler') == ruler
                             and (s.get('automation') or {}).get('Status') == status
                             and (status != 'Ready' or s['automation']['CanStart'])
                             and (contains is None or contains in s['automation']['Detail'])
                             and (not returned or (s['play']['Rates']['Tax'], s['play']['Rates']['Science'])
                                  == ((4, 4) if ruler == 'Script One' else (3, 5))))
                other = 'Script Two' if ruler == 'Script One' else 'Script One'
                assert other not in state['automation']['Detail']
                return state

            enter('directory', str(data)); enter('seed', '99')
            click('hotseat'); click('start'); choose('size', 0); choose('difficulty', 2); choose('opponents', 4)
            choose('barbarians', 0); choose('rules', 0); question('hotseat-options'); click('accept')
            choose('hotseat-timer', 0); state = question('hotseat-count')
            choose('hotseat-count', next(row['Id'] for row in state['prompt']['Options'] if row['Label'] == '2'))
            for name in ('Script One', 'Script Two'):
                choose('gender', 0); state = question('hotseat-tribe'); choose('hotseat-tribe', state['prompt']['Options'][0]['Id'])
                question('names'); enter('leader', name); click('accept'); choose('style', 0)
            playable('Script One'); first = task('Ready', 'Script One')
            assert first['automation']['CanStart'] and first['commandState'][save_control]['enabled']
            checks.append({'name': 'generated-hotseat-script-host-ready'})
            if args.dialog:
                click('script.start')
                wait(lambda s: s.get('prompt') == 'Archived private choice')
                click('script.pause'); task('Paused', 'Script One')
                click(save_control); pending_save = storage / 'Hotseat-Generated.oc2save'
                wait(lambda s: s.get('message') == 'Saved to ' + str(pending_save))
                assert pending_save.read_bytes().startswith(b'OC2DHT02')
                checks.append({'name': 'save-paused-script-with-private-pending-choice'})
                driver.close_window(window); assert process.wait(timeout=10) == 0
                shutil.rmtree(data); script.unlink(); observation.unlink()
                process = subprocess.Popen([*args.adapter, '--human', '--game', 'new', '--observe', str(observation),
                    '--storage-directory', str(storage), '--renderer-settings', str(root / 'renderer.json')], stdout=log, stderr=subprocess.STDOUT)
                wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
                window = driver.window_for(process.pid); driver.wait_placement(window)
                enter('directory', ''); enter('seed', 'invalid'); enter('load-path', str(pending_save)); click('hotseat'); click('load')
                choose('resume-hotseat-scripts', 0)
                for _ in range(5):
                    state = wait(lambda s: s.get('kind') == 'hotseat' and (s.get('handoff') or s.get('prompt') == 'Archived private choice'))
                    if not state.get('handoff'): break
                    assert state['automation'] is None and not state['mapDrawn']
                    old = state['handoff']; click('continue', 'handoffControls'); wait(lambda s: s.get('handoff') != old)
                state = wait(lambda s: s.get('prompt') == 'Archived private choice' and (s.get('automation') or {}).get('Status') == 'Paused')
                assert state['commandState'][save_control]['enabled']
                checks.append({'name': 'cold-load-restores-private-choice-and-explicit-pause'})
                click(save_control); saved_again = storage / 'Hotseat-Loaded.oc2save'
                wait(lambda s: s.get('message') == 'Saved to ' + str(saved_again))
                click('0', 'choices'); task('Paused', 'Script One')
                click('script.pause'); complete = task('Completed', 'Script One')
                assert (complete['play']['Rates']['Tax'], complete['play']['Rates']['Science']) == (4, 4)
                wait(lambda s: (s.get('commandState', {}).get(save_control) or {}).get('enabled'))
                click(save_control); wait(lambda s: s.get('message') == 'Saved to ' + str(saved_again))
                checks.append({'name': 'saved-choice-resumes-to-one-completed-effect'})
                load(saved_again, '', seed='invalid'); choose('resume-hotseat-scripts', 0)
                playable('Script One'); complete = task('Completed', 'Script One')
                assert complete['prompt'] is None and (complete['play']['Rates']['Tax'], complete['play']['Rates']['Science']) == (4, 4)
                checks.append({'name': 'completed-script-reload-does-not-reopen-choice'})
            else:
                click('script.start'); playable('Script Two'); second = task('Ready', 'Script Two')
                assert second['automation']['CanStart'] and second['commandState'][save_control]['enabled'] == args.steps
                checks.append({'name': 'outgoing-script-and-output-concealed'})
                click('script.start'); playable('Script One'); task('Running', 'Script One', 'returned:Script One')
                checks.append({'name': 'first-task-resumes-after-two-handoffs'})
                click('script.pause'); task('Paused', 'Script One'); click('end')
                playable('Script Two'); task('Running', 'Script Two', 'returned:Script Two')
                checks.append({'name': 'second-step-applies-own-rates' if args.steps else 'second-task-resumes-with-own-output'})
                click('script.pause'); task('Paused', 'Script Two'); click('end')
                playable('Script One'); task('Paused', 'Script One', 'returned:Script One')
                checks.append({'name': 'explicit-pause-survives-handoff'})
                if args.steps:
                    secrets['Script One'] = 'ArchiveSecret'
                    click('password'); wait(lambda s: 'new password' in (s.get('handoffText') or ''))
                    secret(secrets['Script One']); wait(lambda s: 'Password changed.' in (s.get('handoffText') or ''))
                    click('continue', 'handoffControls'); task('Paused', 'Script One')
                    wait(lambda s: (s.get('commandState', {}).get(save_control) or {}).get('enabled'))
                    click(save_control); suspended_save = storage / 'Hotseat-Generated.oc2save'
                    wait(lambda s: s.get('message') == 'Saved to ' + str(suspended_save))
                    assert suspended_save.read_bytes().startswith(b'OC2DHT02')
                    checks.append({'name': 'save-paused-current-and-suspended-seat-together'})
                    driver.close_window(window); assert process.wait(timeout=10) == 0
                    shutil.rmtree(data); script.unlink(); observation.unlink()
                    process = subprocess.Popen([*args.adapter, '--human', '--game', 'new', '--observe', str(observation),
                        '--storage-directory', str(storage), '--renderer-settings', str(root / 'renderer.json')], stdout=log, stderr=subprocess.STDOUT)
                    wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
                    window = driver.window_for(process.pid); driver.wait_placement(window)
                    enter('directory', ''); enter('seed', 'invalid'); enter('load-path', str(suspended_save)); click('hotseat'); click('load')
                    question('resume-hotseat-scripts'); click('back')
                    wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('prompt'))
                    checks.append({'name': 'cold-load-script-approval-can-cancel'})
                    driver.advanced_setup(wait, click)
                    click('load'); choose('resume-hotseat-scripts', 0); cold_password = True
                    playable('Script One'); restored_pause = task('Paused', 'Script One', 'returned:Script One')
                    assert restored_pause['automation']['Detail'] == 'seat.lua'
                    assert restored_pause['play']['Rates']['Tax'] == 4 and restored_pause['commandState']['save']['enabled']
                    checks.append({'name': 'cold-load-without-source-retains-current-pause-and-rates'})
                    click(save_control); native_repeat = storage / 'Hotseat-Loaded.oc2save'
                    wait(lambda s: s.get('message') == 'Saved to ' + str(native_repeat))
                    assert native_repeat.read_bytes().startswith(b'OC2DHT02')
                    click('end'); playable('Script Two'); task('Paused', 'Script Two', 'returned:Script Two')
                    click('end'); playable('Script One'); task('Paused', 'Script One', 'returned:Script One')
                    checks.append({'name': 'archived-other-seat-retains-pause-and-reconciles-receipts'})
                click('script.pause'); task('Running', 'Script One'); click('script.cancel')
                state = task('Cancelled', 'Script One')
                wait(lambda s: (s.get('automation') or {}).get('CanStart'))
                assert state['commandState'][save_control]['enabled'] == args.steps
                checks.append({'name': 'native-save-includes-other-seat-state' if args.steps else 'native-save-excludes-other-seat-live-task'})
                click('end'); playable('Script Two'); task('Paused', 'Script Two')
                click('script.cancel'); task('Cancelled', 'Script Two')
                wait(lambda s: (s.get('commandState', {}).get(save_control) or {}).get('enabled'))
                click(save_control); native = storage / ('Hotseat-Loaded.oc2save' if args.steps else 'Hotseat-Generated.oc2save')
                wait(lambda s: s.get('message') == 'Saved to ' + str(native))
                assert native.read_bytes().startswith(b'OC2DHT02' if args.steps else b'OC2DHT01')
                checks.append({'name': 'native-save-after-all-tasks-stop'})
                # Start another outgoing task, then replace the game while it is suspended.
                click('script.start'); playable('Script One'); task('Cancelled', 'Script One')
                children = Path(f'/proc/{process.pid}/task/{process.pid}/children')
                workers = set(children.read_text().split())
                if args.steps: assert not workers, 'Uncommitted step interpreter survived handoff'
                else: assert workers, 'No isolated Lua worker survived its handoff'
                load(native, '', seed='invalid')
                if args.steps: choose('resume-hotseat-scripts', 0)
                playable('Script Two'); restored = task('Cancelled' if args.steps else 'Ready', 'Script Two')
                wait(lambda s: all(not Path('/proc', pid).exists() for pid in workers))
                assert restored['automation']['Detail'] == 'seat.lua' and restored['automation']['CanStart']
                assert restored['commandState']['save']['enabled']
                time.sleep(.3)  # Observation publication precedes the compositor's final paint.
                subprocess.run(['import', '-window', str(window), str(args.output) + '.restored.png'], check=True, timeout=10)
                checks.append({'name': 'replacement-stops-old-workers-and-starts-no-tasks'})
                # A departing player cannot retain an unreachable live task or block saving.
                click('script.start'); playable('Script One'); task('Cancelled' if args.steps else 'Ready', 'Script One')
                click('script.start'); playable('Script Two'); task('Running', 'Script Two', 'returned:Script Two')
                click('script.cancel'); task('Cancelled', 'Script Two')
                wait(lambda s: (s.get('automation') or {}).get('CanStart'))
                click('end'); playable('Script One'); task('Running', 'Script One', 'returned:Script One')
                click('script.pause'); task('Paused', 'Script One')
                workers = set(children.read_text().split())
                if not args.steps: assert workers
                driver.chord('Control_L', 'q')
                wait(lambda s: s.get('prompt') == 'Quit this game?'); click('1', 'choices')
                playable('Script Two'); task('Cancelled', 'Script Two')
                wait(lambda s: all(not Path('/proc', pid).exists() for pid in workers)
                     and (s.get('commandState', {}).get('save') or {}).get('enabled'))
                time.sleep(.3)
                subprocess.run(['import', '-window', str(window), str(args.output) + '.departed.png'], check=True, timeout=10)
                checks.append({'name': 'departed-seat-task-stops-and-releases-native-save'})
            build = json.loads(Path(str(observation) + '.identity.json').read_text()); compiled = validate(build, desktop_automation=True)
            driver.close_window(window); assert process.wait(timeout=10) == 0
            for path, digest in {**content, **artifacts, **reporting}.items(): assert identity.sha(Path(path)) == digest, path
            args.output.write_text(json.dumps({'format': 'openciv2-hotseat-scripts-desktop/1', 'passed': True, 'steps': args.steps, 'dialog': args.dialog,
                'checks': checks, 'identity': build, 'compiledSources': compiled, 'contentInputs': content,
                'authoredScript': script_source, 'invokedArtifacts': artifacts, 'reportingInputs': reporting}, indent=2) + '\n')
            print(f'{len(checks)} graphical hotseat script checks passed.')
        except Exception:
            Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
            if window is not None:
                subprocess.run(['import', '-window', str(window), str(args.output) + '.failure.png'], timeout=10)
            raise
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
