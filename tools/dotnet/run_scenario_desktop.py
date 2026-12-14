#!/usr/bin/env python3
"""Exercise S01 desktop scenario entry, authored briefings, retries and selected-seat play.

Run only on isolated Xvfb. The source is an implementation-generated classic save;
the scenario fixture is authored input, not an original-game observation.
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
    parser.add_argument('--review-width', type=int, choices=[800, 1200])
    parser.add_argument('--assets', type=Path)
    parser.add_argument('--fonts', type=Path)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    args = parser.parse_args()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    content = {str(p.resolve()): identity.sha(p) for p in args.content.iterdir() if p.is_file() and p.name.lower() in leaves}
    artifacts = {str(p.resolve()): identity.sha(p) for parent in [Path(args.adapter[-1]).resolve().parent, args.probe.resolve().parent]
                 for p in parent.rglob('*') if p.is_file() and p.suffix != '.pdb'}
    reporting = {str(p.relative_to(identity.ROOT)): identity.sha(p) for p in (identity.ROOT / 'tools/dotnet').glob('*.py')}
    inputs = {str(args.save.resolve()): identity.sha(args.save)}
    checks = []
    with tempfile.TemporaryDirectory(prefix='oc2-scenario-input-') as directory, open(str(args.output) + '.log', 'w') as log:
        root = Path(directory); observation = root / 'state.json'
        source = root / 'source.SAV'; source.write_bytes(args.save.read_bytes())
        scenario_dir = root / 'scenario'; scenario_dir.mkdir(); scenario = scenario_dir / 'scenario.SCN'
        fixture_command = ['dotnet', str(args.probe), '--desktop-new-scenario', str(source), str(scenario)]
        subprocess.run(fixture_command, check=True, stdout=log, stderr=subprocess.STDOUT)
        events = scenario_dir / 'EVENTS.TXT'
        events.write_text('@BEGINEVENTS\n@IF\nScenarioLoaded\n@THEN\nText\nLoaded setup event %NUMBER0\nENDTEXT\nJustOnce\n@ENDIF\n@ENDEVENTS\n')
        briefing = scenario_dir / 'scenario.TXT'
        briefing.write_text('@SCENARIO\n@TITLE=%STRING0 briefing\n^^Technology %NUMBER0/10\n^^Dates %STRING1 to %STRING2\nAuthored instructions survive loading.\n\n@END\n')
        authored = {'scenario': identity.sha(scenario), 'events': events.read_text(), 'briefing': briefing.read_text()}
        bad = root / 'bad.SAV'; bad.write_bytes(b'not a save')
        command = [*args.adapter, '--observe', str(observation), '--storage-directory', str(root / 'storage'),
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
                raise RuntimeError('Scenario desktop timeout: ' + json.dumps(read()))

            wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned desktop window')
            driver.wait_placement(window)

            if args.review_width:
                height = 600 if args.review_width == 800 else 850
                driver.x.XResizeWindow(driver.display, window, args.review_width, height)
                driver.x.XFlush(driver.display)
                time.sleep(.6)

            def capture(name):
                if not args.review_width: return
                path = Path(str(args.output) + '.' + name + '.png')
                time.sleep(.35)
                subprocess.run(['import', '-window', str(window), str(path)], check=True, timeout=10)
                assert subprocess.check_output(['identify', '-format', '%wx%h', str(path)]).decode() == f'{args.review_width}x{height}'
                checks.append({'name': name, 'capture': identity.sha(path)})

            def click(name):
                if driver.play_surface(window, read, wait, name): return
                state = wait(lambda s: (s.get('controls', {}).get(name) or {}).get('enabled') and s['controls'][name]['height'] > 0)
                time.sleep(.15)
                driver.click(window, read()['controls'][name])

            def enter(name, value):
                if not args.review_width and name in ('directory', 'seed', 'load-path', 'gameplay-path'): driver.advanced_setup(wait, click)
                click(name); driver.chord('Control_L', 'a')
                for char in value:
                    if char == '_': driver.chord('Shift_L', 'minus')
                    elif char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))

            def load(path, content_directory=args.content, scenario_setup=False):
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy'))
                if args.review_width:
                    click('play-scenario' if scenario_setup else 'load-game')
                else:
                    enter('seed', '123')
                enter('directory', str(content_directory.resolve()))
                enter('load-path', str(path.resolve())); click('scenario' if scenario_setup else 'load')

            def playable(after=None):
                for _ in range(80):
                    state = wait(lambda s: s.get('ready') and (s.get('play') or {}).get('CanAct') and s.get('mapDrawn')
                        and (after is None or s['play']['Turn'] > after)
                        or (s.get('command') or {}).get('Interaction') is not None and bool(s.get('choices')))
                    interaction = (state.get('command') or {}).get('Interaction')
                    if interaction is None: return state
                    spec = interaction['Spec']
                    assert 'Loaded setup event' not in spec['Prompt'], 'Consumed load event executed again'
                    choice = spec['DefaultChoice'] if spec['DefaultChoice'] is not None else spec['Choices'][0]
                    def active(s):
                        command = s.get('command') or {}
                        return (command.get('Correlation') == state['command']['Correlation'] and
                                (command.get('Interaction') or {}).get('Id') == interaction['Id'])
                    def ready(s):
                        box = (s.get('choices') or {}).get(str(choice))
                        return active(s) and box and box['enabled'] and box['height'] > 0
                    wait(ready)
                    time.sleep(.2)
                    driver.click(window, wait(ready)['choices'][str(choice)])
                    wait(lambda s: not active(s))
                raise RuntimeError('Scenario exceeded private-decision budget')

            def question(name):
                return wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'] == name
                    and (s.get('controls', {}).get('accept') or {}).get('height', 0) > 0)

            def choose(name, value):
                state = question(name)
                index = next(i for i, row in enumerate(state['prompt']['Options']) if row['Id'] == value)
                driver.select_setup_option(click, state['prompt'], index)
                click('accept')

            def load_event():
                state = question('scenario-load-decision')
                assert state['prompt']['Description'] == 'Loaded setup event 0'
                click('accept'); return question('scenario-briefing')

            def semantic(state):
                play = state['play']
                return {key: play[key] for key in ('Turn', 'Year', 'Gold', 'Civilization', 'Ruler', 'RulerTitle', 'Research', 'Rates', 'Government')} | {
                    'units': [{key: row['Unit'][key] for key in ('Slot', 'Position', 'Type', 'MovesUsed', 'Damage', 'Orders', 'Home')}
                              for row in play['Units']],
                    'cities': [{key: row[key] for key in ('Slot', 'Name', 'Position', 'Size', 'FoodBox', 'ShieldBox', 'Production')}
                               for row in state['cities']['Records']]}

            def save(name='Loaded.SAV'):
                path = root / 'storage' / name
                previous = path.stat().st_mtime_ns if path.exists() else None
                click('save')
                wait(lambda s: path.exists() and path.stat().st_mtime_ns != previous
                     and s.get('message', '').startswith('Saved to ') and not any(x['open'] for x in s['menu']['save']))
                time.sleep(.25)
                return path.read_bytes()

            load(source); first = playable(); initial = save(); baseline = semantic(first)
            old_identity = first['play']['Observation']['Runtime']
            old_observer = first['play']['Observation']['Observer']['Value']
            checks.append({'name': 'existing-game-baseline', 'state': first})

            click('new-game'); load(bad, scenario_setup=True)
            wait(lambda s: s.get('kind') == 'new-game-setup' and 'Could not start' in s.get('message', ''))
            click('return'); returned = playable()
            assert returned['play']['Observation']['Runtime'] == old_identity and save() == initial
            checks.append({'name': 'failed-scenario-preserves-game', 'state': returned})

            click('new-game'); load(scenario, scenario_setup=True); pending = question('scenario-load-decision')
            assert pending['prompt']['Description'] == 'Loaded setup event 0'
            capture('classic-dispatch')
            click('cancel-setup'); wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy'))
            click('return'); returned = playable()
            assert returned['play']['Observation']['Runtime'] == old_identity and save() == initial
            checks.append({'name': 'cancel-load-event-preserves-game', 'state': returned})

            click('new-game'); load(scenario, scenario_setup=True); brief = load_event()
            assert 'scenario.SCN' in brief['prompt']['ScenarioSummary'] and '17/10' in brief['prompt']['ScenarioSummary']
            if args.review_width: assert brief['prompt']['BriefingUnit'] is None
            capture('authored')
            assert brief['prompt']['Title'] == 'Authored campaign briefing'
            assert 'Technology 17/10' in brief['prompt']['Description'] and '249' in brief['prompt']['Description']
            assert 'Authored instructions survive loading.' in brief['prompt']['Description']
            assert '%STRING' not in brief['prompt']['Description']
            subprocess.run(['import', '-window', str(window), str(args.output) + '.briefing.png'], check=True, timeout=10)
            click('back'); question('scenario-file'); click('back')
            wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy')); click('return'); returned = playable()
            assert returned['play']['Observation']['Runtime'] == old_identity and save() == initial
            checks.append({'name': 'authored-briefing-and-file-cancel', 'briefing': brief, 'state': returned})

            if args.review_width:
                # F06: the fixture has no multiplayer or EVNT tail. Give the
                # objective side the active settler for S01's illustrated path.
                data = bytearray(scenario.read_bytes())
                parameters = len(data) - 0x152 - 100
                assert data[parameters+2:][:18] == b'Authored campaign\0'
                data[parameters+0x5a:parameters+0x5c] = old_observer.to_bytes(2, 'little')
                scenario.write_bytes(data)
                authored['objectiveScenario'] = identity.sha(scenario)
            click('new-game'); load(scenario, scenario_setup=True); illustrated = load_event()
            if args.review_width:
                assert illustrated['prompt']['BriefingUnit'] == 0
                capture('illustrated')
            click('accept')
            civs = question('scenario-civilization')['prompt']['Options']
            capture('sides')
            assert all(row['Label'] == f"Scenario People {row['Id']} — Scenario Leader {row['Id']}" for row in civs)
            selected = next(row['Id'] for row in civs if row['Id'] != old_observer)
            choose('scenario-civilization', selected); choose('scenario-difficulty', 2)
            question('scenario-gender'); click('back'); question('scenario-difficulty'); click('accept')
            choose('scenario-gender', 1); question('scenario-leader'); click('back'); question('scenario-difficulty'); click('accept')
            choose('scenario-gender', 0); question('scenario-leader')
            enter('leader', 'abcdefghijklmnopqrstuvwx'); click('accept')
            wait(lambda s: '23 characters' in s.get('message', ''))
            enter('leader', 'Scenario Pilot'); click('accept'); loaded = playable()
            assert loaded['play']['Observation']['Runtime'] != old_identity
            assert loaded['play']['Observation']['Observer']['Value'] == selected
            assert 'Scenario Pilot' in loaded['play']['Ruler']
            assert loaded['play']['Civilization'] == f'Scenario People {selected}'
            checks.append({'name': 'selected-human-retries-name-bound-and-play', 'state': loaded, 'offered': civs})
            subprocess.run(['import', '-window', str(window), str(args.output) + '.game.png'], check=True, timeout=10)
            completed = save('Scenario.SAV'); consumed = root / 'consumed.SAV'; consumed.write_bytes(completed)
            Path(str(args.output) + '.SAV').write_bytes(completed)
            click('new-game'); load(consumed); resumed = playable()
            assert resumed['play']['Observation']['Observer']['Value'] == selected
            expected = semantic(loaded)
            if args.review_width:
                # S01 resets to default titles. F06 §Names step 16 retains
                # the Roman title when the stored plural is Scenario People 1.
                assert selected == 1 and expected['Government']['Id'] == 1 and expected['RulerTitle'] == 'Emperor'
                expected['RulerTitle'] = 'Dictator'
            assert semantic(resumed) == expected
            checks.append({'name': 'scenario-save-resumes-selected-seat', 'state': resumed})
            click('end'); continued = playable(after=resumed['play']['Turn'])
            checks.append({'name': 'selected-seat-continues-human-ai-round', 'state': continued})

            current = save(); current_id = continued['play']['Observation']['Runtime']
            briefing.unlink()
            click('new-game'); load(scenario, scenario_setup=True); generic = load_event()
            assert generic['prompt']['BriefingUnit'] is None
            capture('generic')
            assert 'Authored campaign' in generic['prompt']['Description'] and '17/10' in generic['prompt']['Description']
            assert '%STRING' not in generic['prompt']['Description'] and '249' in generic['prompt']['Description']
            click('cancel-setup'); wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy'))
            click('return'); returned = playable()
            assert returned['play']['Observation']['Runtime'] == current_id and save() == current
            checks.append({'name': 'generic-briefing-and-cancel', 'briefing': generic, 'state': returned})
            build = json.loads(Path(str(observation) + '.identity.json').read_text()); compiled = validate(build)
            driver.close_window(window); assert process.wait(timeout=10) == 0
            checks.append({'name': 'native-close', 'exitCode': 0})
            if any(identity.sha(Path(path)) != digest for path, digest in {**artifacts, **content, **inputs}.items()) or any(
                    identity.sha(identity.ROOT / path) != digest for path, digest in reporting.items()):
                raise RuntimeError('Inputs changed during native run')
            args.output.write_text(json.dumps({'format': 'openciv2-scenario-desktop/1', 'checks': checks, 'identity': build,
                'compiledSources': compiled, 'contentInputs': content, 'saveInputs': inputs, 'authoredFixture': authored,
                'fixtureCommand': fixture_command, 'command': command, 'reportingSources': reporting, 'invokedArtifacts': artifacts}, indent=2) + '\n')
            print(f'{len(checks)} scenario desktop checks passed.')
        except BaseException:
            if 'window' in locals() and window:
                subprocess.run(['import', '-window', str(window), str(args.output) + '.failure.png'], timeout=10)
            Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
            Path(str(args.output) + '.partial.json').write_text(json.dumps(checks, indent=2))
            raise
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
