#!/usr/bin/env python3
"""Exercise explicit native package selection, localized briefings and owned continuation.

Run only on isolated Xvfb. The source is an implementation-generated classic save;
the scenario fixture is authored input, not an original-game observation.
"""
import argparse
import hashlib
import io
import wave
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
        parent = root / 'parent'; parent.mkdir(); leaf = root / 'leaf'; leaf.mkdir()
        def put_source(directory, name, value):
            data = value if isinstance(value, bytes) else json.dumps(value, ensure_ascii=False).encode()
            (directory / name).write_bytes(data)
            return {'path': name, 'sha256': hashlib.sha256(data).hexdigest()}
        base = {'format': 'openciv2-content-pack/1', 'id': 'fixture.base', 'revision': 1,
                'profile': 'classic-mge-5.4.0f', 'defaultLocale': 'en', 'base': None,
                'provenance': {'authors': ['OpenCiv2 test authors'], 'license': 'MIT',
                    'notes': ['Hybrid fixture: installed classic rules/text supply other gameplay services.']},
                'compatibility': None, 'files': {}, 'gameplay': {'builtin': 'classic-mge-5.4.0f', 'revision': 1}}
        formats = {'rules':'openciv2-rules/1', 'cityNames':'openciv2-city-names/1', 'cityPreferences':'openciv2-city-preferences/1'}
        # Unused catalogs remain resolver envelopes; this fixture is not standalone native content.
        for key, form in formats.items(): base['files'][key] = put_source(parent, key + '.json', {'format': form})
        base['files']['events'] = put_source(parent, 'events.json', {'format':'openciv2-events/1', 'events':[
            {'id':'event.load', 'trigger':{'type':'scenarioLoaded'}, 'once':True,
             'actions':{'showText':{'lines':['Loaded native %STRING0 世界']}, 'playSound':{'sound':'sound.test'}, 'playMusic':{'track':1}}}]})
        for locale in ('en', 'fr'):
            message = {'id':'briefing.authored', 'parameters':{'name':'text','technologyParadigm':'integer','start':'text','end':'text'},
                'title':[{'text':locale + ' package briefing'}],
                'body':[{'text':'Literal %STRING0 世界\n'}, {'parameter':'name'}, {'text':'\nCost '}, {'parameter':'technologyParadigm'},
                        {'text':'/10\n'}, {'parameter':'start'}, {'text':' to '}, {'parameter':'end'}],
                'choices':[{'id':'reselect','label':[{'text':'Choose again'}]}, {'id':'continue','label':[{'text':'Begin campaign'}]}],
                'defaults':{'choice':'continue'}}
            text = {'format':'openciv2-text/1', 'locale':locale, 'labels':[], 'helpTopics':[], 'facts':[], 'productionAdvice':{},
                'messages':[message, {'id':'scenario.loaded', 'parameters':{'name':'text'}, 'body':[{'text':locale + ' generic '}, {'parameter':'name'}],
                'choices':[{'id':'continue','label':[{'text':'Continue'}]}]}]}
            docs = {'format':'openciv2-documents/1', 'locale':locale, 'credits':[],
                'briefings':[{'id':'briefing.campaign','scenario':'scenario.campaign','message':'briefing.authored'}]}
            for key, value in {'text':text, 'documents':docs, 'menus':{'format':'openciv2-menus/1','locale':locale},
                'encyclopedia':{'format':'openciv2-encyclopedia/1','locale':locale}, 'council':{'format':'openciv2-council/1','locale':locale}}.items():
                base['files'].setdefault(key, {})[locale] = put_source(parent, key + '.' + locale + '.json', value)
        world = put_source(parent, 'world.scn', scenario.read_bytes())
        base['scenarios'] = [{'id':'scenario.campaign','world':world}, {'id':'scenario.fallback','world':world}]
        # Separate declared files avoid resolver alias rejection for shared backing content.
        base['scenarios'][1]['world'] = put_source(parent, 'fallback.scn', scenario.read_bytes())
        sound = io.BytesIO()
        with wave.open(sound, 'wb') as output:
            output.setnchannels(1); output.setsampwidth(2); output.setframerate(8000); output.writeframes(bytes(160))
        base['resources'] = [{'id':'sound.test','kind':'audio', **put_source(parent, 'test.wav', sound.getvalue())}]
        parent_manifest = parent / 'content.json'; put_source(parent, 'content.json', base)
        overlay = {'format':base['format'], 'id':'fixture.overlay', 'revision':1, 'profile':base['profile'],
            'defaultLocale':'en', 'base':{'id':base['id'], 'revision':1, 'sha256':identity.sha(parent_manifest)},
            'files':{}, 'provenance':base['provenance']}
        package = leaf / 'content.json'; put_source(leaf, 'content.json', overlay)
        for directory in (leaf, parent):
            (directory / 'EVENTS.TXT').write_text('Invalid adjacent classic events must not be read.')
            (directory / 'nearby.lua').write_text('error("Do not discover or run this")')
        authored = {str(p.relative_to(root)):identity.sha(p) for directory in (leaf,parent) for p in directory.iterdir()}
        bad = root / 'bad.SAV'; bad.write_bytes(b'not a save')
        command = [*args.adapter, '--observe', str(observation), '--storage-directory', str(root / 'storage'),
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
                raise RuntimeError('Scenario desktop timeout: ' + json.dumps(read()))

            wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('load'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned desktop window')
            driver.wait_placement(window)

            def click(name):
                state = wait(lambda s: (s.get('controls', {}).get(name) or {}).get('enabled') and s['controls'][name]['height'] > 0)
                # Setup replaces its controls between answers; wait for the new layout
                # to settle before using snapshot coordinates for a single real click.
                box = state['controls'][name]; stable = time.monotonic()
                while time.monotonic() - stable < .2:
                    time.sleep(.03)
                    next_box = (read().get('controls', {}).get(name) or {})
                    if next_box != box:
                        state = wait(lambda s: (s.get('controls', {}).get(name) or {}).get('enabled')
                            and s['controls'][name]['height'] > 0)
                        box = state['controls'][name]; stable = time.monotonic()
                print('Click', name, box, flush=True)
                driver.click(window, box)

            def enter(name, value):
                click(name); driver.chord('Control_L', 'a')
                for char in value:
                    if char == '_': driver.chord('Shift_L', 'minus')
                    elif char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))

            def load(path, content_directory=args.content, scenario_setup=False):
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy'))
                enter('directory', str(content_directory.resolve())); enter('seed', '123')
                enter('load-path', str(path.resolve())); click('native-scenario' if scenario_setup else 'load')

            def playable(after=None):
                for _ in range(80):
                    state = wait(lambda s: s.get('ready') and (s.get('play') or {}).get('CanAct') and s.get('mapDrawn')
                        and (after is None or s['play']['Turn'] > after)
                        or (s.get('command') or {}).get('Interaction') is not None and bool(s.get('choices')))
                    interaction = (state.get('command') or {}).get('Interaction')
                    if interaction is None: return state
                    spec = interaction['Spec']
                    assert 'Loaded native' not in spec['Prompt'], 'Consumed load event executed again'
                    choice = spec['DefaultChoice'] if spec['DefaultChoice'] is not None else spec['Choices'][0]
                    driver.click(window, state['choices'][str(choice)])
                    wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != interaction['Id'])
                raise RuntimeError('Scenario exceeded private-decision budget')

            def question(name):
                return wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'] == name
                    and (s.get('controls', {}).get('accept') or {}).get('height', 0) > 0)

            def choose(name, value):
                state = question(name)
                index = next(i for i, row in enumerate(state['prompt']['Options']) if row['Id'] == value)
                click('options'); driver.key('Home')
                for _ in range(index): driver.key('Down')
                driver.key('Return'); click('accept')

            def package_briefing(selected=0):
                question('native-parent'); enter('parent-path', str(parent_manifest.resolve())); click('accept')
                choose('native-locale', 1); choose('native-scenario', selected)
                event = question('scenario-load-decision')
                assert event['prompt']['Description'] == 'Loaded native %STRING0 世界'
                click('accept'); return question('scenario-briefing')

            def semantic(state):
                play = state['play']
                return {key: play[key] for key in ('Turn', 'Year', 'Gold', 'Civilization', 'Ruler', 'RulerTitle', 'Research', 'Rates', 'Government')} | {
                    'units': [{key: row['Unit'][key] for key in ('Slot', 'Position', 'Type', 'MovesUsed', 'Damage', 'Orders', 'Home')}
                              for row in play['Units']],
                    'cities': [{key: row[key] for key in ('Slot', 'Name', 'Position', 'Size', 'FoodBox', 'ShieldBox', 'Production')}
                               for row in state['cities']['Records']]}

            def save(name='Loaded.SAV'):
                click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                return (root / 'storage' / name).read_bytes()

            load(source); first = playable(); initial = save(); baseline = semantic(first)
            old_identity = first['play']['Observation']['Runtime']
            old_observer = first['play']['Observation']['Observer']['Value']
            checks.append({'name': 'existing-game-baseline', 'state': first})

            click('new-game'); load(bad, scenario_setup=True)
            wait(lambda s: s.get('kind') == 'new-game-setup' and 'Could not start' in s.get('message', ''))
            click('return'); returned = playable()
            assert returned['play']['Observation']['Runtime'] == old_identity and save() == initial
            checks.append({'name':'invalid-package-preserves-game','state':returned})

            click('new-game'); load(package, scenario_setup=True); question('native-parent'); click('back')
            wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy')); click('return'); returned = playable()
            assert returned['play']['Observation']['Runtime'] == old_identity and save() == initial
            checks.append({'name':'missing-parent-cancel-preserves-game','state':returned})

            click('new-game'); load(package, scenario_setup=True); brief = package_briefing()
            assert brief['prompt']['Title'] == 'fr package briefing'
            assert 'Literal %STRING0 世界' in brief['prompt']['Description'] and 'Cost 17/10' in brief['prompt']['Description']
            assert 'scenario.campaign' in brief['prompt']['Description'] and '249' in brief['prompt']['Description']
            assert brief['prompt']['Selected'] == 0 and [o['Id'] for o in brief['prompt']['Options']] == [-1,0]
            subprocess.run(['import', '-window', str(window), str(args.output) + '.briefing.png'], check=True, timeout=10)
            choose('scenario-briefing', -1); question('native-retry'); click('back')
            wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy')); click('return'); returned = playable()
            assert returned['play']['Observation']['Runtime'] == old_identity and save() == initial
            checks.append({'name':'localized-literal-briefing-and-reselect','briefing':brief})

            click('new-game'); load(package, scenario_setup=True); generic = package_briefing(1)
            assert generic['prompt']['Description'].startswith('fr generic scenario.fallback')
            click('cancel-setup'); wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy')); click('return'); playable()
            checks.append({'name':'native-generic-fallback','briefing':generic})

            click('new-game'); load(package, scenario_setup=True); package_briefing(); click('accept')
            choose('scenario-civilization', old_observer); choose('scenario-difficulty', 2); choose('scenario-gender', 0)
            question('scenario-leader'); enter('leader', 'Native Pilot'); click('accept'); loaded = playable()
            completed = save('Scenario.oc2save'); assert completed.startswith(b'OC2SCN01')
            capsule = root / 'continued.oc2save'; capsule.write_bytes(completed)
            Path(str(args.output) + '.oc2save').write_bytes(completed)
            checks.append({'name':'native-package-play-and-save','state':loaded})
            subprocess.run(['import', '-window', str(window), str(args.output) + '.game.png'], check=True, timeout=10)
            # A damaged capsule must leave the active native owner available.
            damaged = root / 'damaged.oc2save'; data = bytearray(completed); data[20] ^= 1; damaged.write_bytes(data)
            click('new-game'); load(damaged)
            wait(lambda s: s.get('kind') == 'new-game-setup' and 'Could not start' in s.get('message', ''))
            click('return'); returned = playable()
            assert returned['play']['Observation']['Runtime'] == loaded['play']['Observation']['Runtime']
            assert save('Scenario.oc2save') == completed
            checks.append({'name':'invalid-native-capsule-preserves-game','state':returned})
            parent.rename(root / 'removed-parent'); leaf.rename(root / 'removed-leaf')
            click('new-game'); load(capsule); resumed = playable()
            assert semantic(resumed) == semantic(loaded)
            assert save('Loaded.oc2save').startswith(b'OC2SCN01')
            assert not parent.exists() and not leaf.exists()
            checks.append({'name':'native-save-resume-without-mounts','state':resumed})
            click('end'); continued = playable(after=resumed['play']['Turn'])
            autos = list((root / 'storage').glob('*Auto*.oc2save'))
            assert autos and all(p.read_bytes().startswith(b'OC2SCN01') for p in autos)
            checks.append({'name':'native-human-ai-round-and-autosave','state':continued})
            build = json.loads(Path(str(observation) + '.identity.json').read_text()); compiled = validate(build)
            driver.close_window(window); assert process.wait(timeout=10) == 0
            checks.append({'name': 'native-close', 'exitCode': 0})
            if any(identity.sha(Path(path)) != digest for path, digest in {**artifacts, **content, **inputs}.items()) or any(
                    identity.sha(identity.ROOT / path) != digest for path, digest in reporting.items()):
                raise RuntimeError('Inputs changed during native run')
            args.output.write_text(json.dumps({'format': 'openciv2-native-scenario-desktop/1', 'checks': checks, 'identity': build,
                'compiledSources': compiled, 'contentInputs': content, 'saveInputs': inputs, 'authoredFixture': authored,
                'fixtureCommand': fixture_command, 'command': command, 'reportingSources': reporting, 'invokedArtifacts': artifacts}, indent=2) + '\n')
            print(f'{len(checks)} native scenario desktop checks passed.')
        except BaseException:
            from PIL import ImageGrab
            ImageGrab.grab(xdisplay=__import__('os').environ['DISPLAY']).save(str(args.output) + '.failure.png')
            Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
            Path(str(args.output) + '.partial.json').write_text(json.dumps(checks, indent=2))
            raise
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
