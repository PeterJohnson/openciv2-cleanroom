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
import shutil
import struct
import time

from run_application_native import X11
from hotseat_scenario_inputs import add_scenario_cities, add_scenario_messages
from run_application import validate
import write_identity as identity


JOINT_SCENARIO_SOURCE = br"""
return function(s)
  local r=scenario.identity().recipients[1]
  if s.phase=='start' then
    return {next='choice',data={},command='scenario.change-money civilization='..r.civilization..' amount=7'}
  elseif s.phase=='choice' then
    assert(s.previous.status=='Completed')
    local spec=[[{\"version\":1,\"kind\":\"choose\",\"prompt\":\"Saved package branch\",\"options\":[{\"id\":\"go\",\"label\":\"Go\"},{\"id\":\"stay\",\"label\":\"Stay\"}]}]]
    return {next='branch',data={},command='scenario.dialog recipient='..r.participant..' spec="'..spec..'"'}
  elseif s.phase=='branch' then
    assert(s.previous.result.outcome=='Accepted' and s.previous.result.choice=='go')
    return {next='done',data={},command='scenario.change-money civilization='..r.civilization..' amount=13'}
  else
    assert(s.previous.status=='Completed')
    return {done=true,data={}}
  end
end
"""


def scenario_checkpoint(image):
    """Validate and unwrap the captured-resource desktop envelope when present."""
    if image.startswith(b'OC2DSK03'):
        assert hashlib.sha256(image[:-32]).digest() == image[-32:]
        length, = struct.unpack_from('<i', image, 8)
        assert 0 < length <= len(image) - 48
        resources = image[16 + length:-32]
        size, = struct.unpack_from('<i', image, 12 + length)
        assert len(resources) == size and resources[:8] in (b'OC2GRC01', b'OC2GRC02', b'OC2GRC03', b'OC2GRC04', b'OC2GRC05', b'OC2GRC06', b'OC2GRC07', b'OC2GRC08')
        assert hashlib.sha256(resources[:-32]).digest() == resources[-32:]
        return image[12:12 + length]
    return image


def owner_version(image):
    """Validate the desktop/task/owner envelopes and report the actual owner boundary."""
    image = scenario_checkpoint(image)
    for magic in (b'OC2DSK01', b'OC2TASK1'):
        assert image.startswith(magic) and hashlib.sha256(image[:-32]).digest() == image[-32:]
        length, = struct.unpack_from('<i', image, 8)
        assert 0 < length <= len(image) - 44
        image = image[12:12 + length]
    assert image[:8] in (b'OC2OWN01', b'OC2OWN02', b'OC2OWN03', b'OC2OWN04', b'OC2OWN05', b'OC2OWN06', b'OC2OWN07')
    assert hashlib.sha256(image[:-32]).digest() == image[-32:]
    return image[:8].decode('ascii')


def grant_checkpoint_state(image, owner_magic=b'OC2OWN03', command_magic=b'OC2CMD01'):
    """Compare a scenario checkpoint without deadlines, allowing its captured clock to rebase."""
    def checked(value, magic):
        assert value.startswith(magic) and hashlib.sha256(value[:-32]).digest()==value[-32:]

    def block(value, offset):
        length,=struct.unpack_from('<i',value,offset)
        assert 0 <= length <= len(value)-offset-36
        return value[offset+4:offset+4+length],offset+4+length

    retained=[]
    captured_image=image
    image = scenario_checkpoint(image)
    for magic in (b'OC2DSK01',b'OC2TASK1'):
        checked(image,magic); child,end=block(image,8)
        retained.append(image[end:-32]); image=child
    checked(image,owner_magic); offset=8
    for index in range(6):
        component,offset=block(image,offset)
        if index==4:
            checked(component,command_magic); assert len(component)>=112
            # The command profile's ninth u64 is the sampled monotonic clock. The retained
            # tasks and grant have no deadlines; all other bytes must match.
            component=component[:72]+bytes(8)+component[80:-32]
        retained.append(component)
    assert offset==len(image)-32
    if captured_image.startswith(b'OC2DSK03'):
        size,=struct.unpack_from('<i',captured_image,8)
        retained.append(captured_image[12+size:-32])
    return retained


def scenario_values(image):
    """Inspect the documented owned variable component, never an in-memory engine view."""
    def checked(value, magic):
        assert value.startswith(magic) and len(value) >= 40
        assert hashlib.sha256(value[:-32]).digest() == value[-32:]
        return value

    def block(value, offset):
        length, = struct.unpack_from('<i', value, offset)
        assert 0 < length <= len(value) - offset - 4 - 32
        return value[offset + 4:offset + 4 + length], offset + 4 + length

    image = scenario_checkpoint(image)
    if image.startswith(b'OC2DSK01'):
        checked(image, b'OC2DSK01'); image, _ = block(image, 8)
        checked(image, b'OC2TASK1'); image, _ = block(image, 8)
        checked(image, (b'OC2OWN01', b'OC2OWN02', b'OC2OWN03', b'OC2OWN04', b'OC2OWN05', b'OC2OWN06', b'OC2OWN07')); image, _ = block(image, 8)
    checked(image, b'OC2WLD02')
    offset = 8
    for _ in range(7): component, offset = block(image, offset)
    assert offset == len(image) - 32
    checked(component, b'OC2VAR01')
    version, count = struct.unpack_from('<Ii', component, 8)
    assert version == 3 and count == 2
    offset = 16

    def number(fmt):
        nonlocal offset
        value, = struct.unpack_from(fmt, component, offset); offset += struct.calcsize(fmt)
        return value

    def text():
        nonlocal offset
        length = number('<i'); assert 0 <= length <= 256 and offset + length * 2 <= len(component) - 32
        value = component[offset:offset + length * 2].decode('utf-16-le', errors='surrogatepass')
        offset += length * 2
        return value

    def scalar():
        tag = number('<B')
        if tag == 0: return number('<i')
        if tag == 1:
            value = number('<B'); assert value in (0, 1)
            return bool(value)
        assert tag == 2
        return text()

    declarations = [(text(), scalar()) for _ in range(count)]
    revision = number('<Q'); values = {name: scalar() for name, _ in declarations}
    assert declarations == [('campaign.open', False), ('campaign.phase', 0)]
    assert offset == len(component) - 32
    return {'version': version, 'revision': revision, 'values': values, 'sha256': hashlib.sha256(component).hexdigest()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--content', type=Path, required=True)
    parser.add_argument('--save', type=Path, required=True)
    parser.add_argument('--probe', type=Path, required=True)
    parser.add_argument('--review-width', type=int, choices=[800, 1200])
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--scenario-scripts', action='store_true', help='Use the Lua desktop host and exercise explicit declared-script activation')
    parser.add_argument('--ordinary-player', action='store_true', help='With --player-steps, run ordinary task continuation instead of joint scenario tasks')
    parser.add_argument('--player-steps', action='store_true', help='Run joint player/scenario continuation checks instead of the legacy scenario regression')
    parser.add_argument('--scenario-values', action='store_true', help='Exercise declared values across private choices, desktop checkpoints and replay')
    parser.add_argument('--scenario-grants', action='store_true', help='Exercise a nested Great Library government checkpoint; requires a multi-civilization city save')
    parser.add_argument('--technology-task', action='store_true', help='Run focused desktop technology-task checkpoint, cold restore and replay checks')
    parser.add_argument('--creation-task', action='store_true', help='Run focused desktop creation-task first-contact checkpoint, cold restore and replay checks')
    parser.add_argument('--creation-event', action='store_true', help='Qualify a turn-entry creation event, its late treasury/text tail and native owner restoration')
    parser.add_argument('--creation-contact', choices=('refuse','audience','intelligence'), default='refuse', help='With --creation-task or --creation-event, qualify nested audience/gift choices or a prepared intelligence report')
    parser.add_argument('--record-replay', action='store_true', help='Record accepted owners and replay from captured resources after hiding their source directories')
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    args = parser.parse_args()
    if args.ordinary_player and not args.player_steps: parser.error('--ordinary-player requires --player-steps')
    if args.player_steps and (not args.scenario_scripts or args.record_replay): parser.error('--player-steps requires --scenario-scripts without recording')
    if args.record_replay and not args.scenario_scripts: parser.error('--record-replay requires --scenario-scripts')
    if args.scenario_values and not args.record_replay: parser.error('--scenario-values requires --record-replay and --scenario-scripts')
    if args.scenario_grants and not args.record_replay: parser.error('--scenario-grants requires --record-replay and --scenario-scripts')
    if (args.technology_task or args.creation_task or args.creation_event) and (not args.record_replay or args.player_steps or args.scenario_grants or args.scenario_values or sum((args.technology_task,args.creation_task,args.creation_event))>1):
        parser.error('--technology-task/--creation-task/--creation-event requires --record-replay/--scenario-scripts without the other specialized modes')
    if args.creation_contact != 'refuse' and not (args.creation_task or args.creation_event): parser.error('--creation-contact requires --creation-task or --creation-event')
    args.output.parent.mkdir(parents=True, exist_ok=True)
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    content = {str(p.resolve()): identity.sha(p) for p in args.content.iterdir() if p.is_file() and p.name.lower() in leaves}
    artifacts = {str(p.resolve()): identity.sha(p) for parent in [Path(args.adapter[-1]).resolve().parent, args.probe.resolve().parent]
                 for p in parent.rglob('*') if p.is_file() and p.suffix != '.pdb'}
    reporting = {str(p.relative_to(identity.ROOT)): identity.sha(p) for p in (identity.ROOT / 'tools/dotnet').glob('*.py')}
    inputs = {str(args.save.resolve()): identity.sha(args.save)}
    checks = []; scripted_fixture = {}
    with tempfile.TemporaryDirectory(prefix='oc2-scenario-input-') as directory, open(str(args.output) + '.log', 'w') as log:
        root = Path(directory); observation = root / 'state.json'
        if args.record_replay:
            copied = root / 'classic'; copied.mkdir()
            for source_path in content: shutil.copy2(source_path, copied / Path(source_path).name)
            args.content = copied
        replay_path = Path(str(args.output) + '.replay').resolve()
        source = root / 'source.SAV'; source.write_bytes(args.save.read_bytes())
        scenario_dir = root / 'scenario'; scenario_dir.mkdir(); scenario = scenario_dir / 'scenario.SCN'
        fixture_command = ['dotnet', str(args.probe), '--desktop-creation-event' if args.creation_event else '--desktop-creation-scenario' if args.creation_task else '--desktop-grant-scenario' if args.scenario_grants or args.technology_task else '--desktop-new-scenario', str(source), str(scenario)]
        if args.scenario_grants or args.technology_task or args.creation_task or args.creation_event:
            fixture_command.append(str(next(p for p in args.content.iterdir() if p.name.lower()=='rules.txt')))
        if args.creation_event: fixture_command.append(str(root/'creation-event.json'))
        if args.creation_contact == 'intelligence': fixture_command.append('intelligence')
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
        base['files']['rules'] = put_source(parent, 'rules.json', {'format': 'openciv2-rules/1'})
        add_scenario_cities(base, lambda name, value: put_source(parent, name, value),
                            next(p for p in args.content.iterdir() if p.name.lower() == 'rules.txt'))
        opening = ['Loaded native %STRING0 世界']
        pair = args.review_width and not args.scenario_scripts
        if pair:
            opening += ['The river road is open.', '']
            opening += [f'Station {i} — A messenger has reached the northern ferry. The merchants will wait at the market until sunset. Bring fresh horses and deliver the sealed papers to the watch captain before departing.'
                        for i in range(1, 17)]
            opening.append('End of dispatch.')
        events = [
            {'id':'event.load', 'trigger':{'type':'scenarioLoaded'}, 'once':True,
             'actions':{'showText':{'lines':opening}, 'playSound':{'sound':'sound.test'}, 'playMusic':{'track':1}}}]
        followup = 'Morning dispatch'
        if pair:
            events.append({'id':'event.dispatch', 'trigger':{'type':'scenarioLoaded'}, 'once':True,
                           'actions':{'showText':{'lines':[followup]}}})
        base['files']['events'] = put_source(parent, 'events.json', {'format':'openciv2-events/1', 'events':events})
        for locale in ('en', 'fr'):
            message = {'id':'briefing.authored', 'parameters':{'name':'text','technologyParadigm':'integer','start':'text','end':'text'},
                'title':[{'text':locale + ' package briefing'}],
                'body':[{'text':'Literal %STRING0 世界\n'}, {'parameter':'name'}, {'text':'\nCost '}, {'parameter':'technologyParadigm'},
                        {'text':'/10\n'}, {'parameter':'start'}, {'text':' to '}, {'parameter':'end'}],
                'choices':[{'id':'reselect','label':[{'text':'Choose again'}]}, {'id':'continue','label':[{'text':'Begin campaign'}]}],
                'defaults':{'choice':'continue'}}
            calendar_labels = [('before', 'BC'), ('after', 'AD'), *zip(
                ('january', 'february', 'march', 'april', 'may', 'june',
                 'july', 'august', 'september', 'october', 'november', 'december'),
                ('Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'))]
            text = {'format':'openciv2-text/1', 'locale':locale,
                'labels':[{'id':'calendar.' + key, 'text':value} for key, value in calendar_labels],
                'helpTopics':[], 'facts':[], 'productionAdvice':{},
                'messages':[message, {'id':'scenario.loaded', 'parameters':{'name':'text'}, 'body':[{'text':locale + ' generic '}, {'parameter':'name'}],
                'choices':[{'id':'continue','label':[{'text':'Continue'}]}]}]}
            add_scenario_messages(text)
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
        command = [*args.adapter, *(['--human'] if args.scenario_scripts else []), *(['--record', str(replay_path)] if args.record_replay else []), '--observe', str(observation), '--storage-directory', str(root / 'storage'),
                   '--renderer-settings', str(root / 'renderer.json')]
        initial_command = command.copy()
        process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT)
        driver = X11()
        try:
            def replay_recording(path):
                hidden=[]
                try:
                    for original in (args.content, parent, leaf, scenario_dir, root/'storage'):
                        if original.exists():
                            moved=original.with_name(original.name+'-replay-hidden'); original.rename(moved); hidden.append((original,moved))
                    result=Path(str(path)+'.world')
                    replay_command=[*args.adapter,'--replay',str(path),'--output',str(result)]
                    subprocess.run(replay_command,check=True,stdout=log,stderr=subprocess.STDOUT,timeout=90)
                    world=result.read_bytes(); assert world.startswith((b'OC2WLD01', b'OC2WLD02'))
                    assert not any(original.exists() for original,_ in hidden), 'Replay recreated a source directory'
                    if args.scenario_values:
                        values=scenario_values(world)
                        assert values['revision']==2 and values['values']=={'campaign.open':True,'campaign.phase':2}
                        checks.append({'name':'declared-values-source-hidden-replay','values':values})
                    trace=path.read_bytes(); segments=[]
                    if trace.startswith(b'OC2MULT1'):
                        count=struct.unpack_from('<i',trace,8)[0]; offset=12
                        for _ in range(count):
                            length=struct.unpack_from('<i',trace,offset)[0]; offset+=4
                            segments.append(trace[offset:offset+length]); offset+=length
                    else: segments=[trace]
                    native=[value for value in segments if value.startswith(b'OC2DNR01')]
                    assert native
                    assert hashlib.sha256(world).digest()==native[-1][-64:-32]
                    # Damage with a valid outer digest must still fail bounded admission.
                    original=native[-1]; document_length=struct.unpack_from('<i',original,8)[0]
                    environment_start=16+document_length
                    environment_length=struct.unpack_from('<i',original,12+document_length)[0]
                    environment=original[environment_start:environment_start+environment_length]
                    def skip_text(offset): return offset+4+2*struct.unpack_from('<i',environment,offset)[0]
                    position=8
                    for _ in range(3): position=skip_text(position)
                    position+=4+struct.unpack_from('<i',environment,position)[0]
                    storage_count=position; count=struct.unpack_from('<i',environment,position)[0]; position+=4
                    first_name=position if count else None
                    for _ in range(count):
                        position=skip_text(position); position+=4+struct.unpack_from('<i',environment,position)[0]
                    wave_count=position; count=struct.unpack_from('<i',environment,position)[0]; position+=4
                    for _ in range(count):
                        position=skip_text(skip_text(position)); length=struct.unpack_from('<i',environment,position)[0]
                        position+=4+max(0,length)
                    view_flag=position+8
                    malformed={}
                    def changed_environment(label,offset,value):
                        changed=bytearray(environment); struct.pack_into('<i',changed,offset,value); malformed[label]=changed
                    changed_environment('environment-name',8,2147483647)
                    changed_environment('storage-count',storage_count,129)
                    changed_environment('wave-count',wave_count,129)
                    changed=bytearray(environment); changed[view_flag]=2; malformed['view-flag']=changed
                    malformed['trailing-environment']=environment+b'\0'
                    if first_name is not None:
                        changed=bytearray(environment); struct.pack_into('<H',changed,first_name+4,ord('/')); malformed['storage-path']=changed
                    changed=bytearray(environment); changed[12]^=1; malformed['service-identity']=changed
                    damaged=bytearray(original); struct.pack_into('<i',damaged,8,2147483647)
                    cases={'envelope-length':damaged}
                    for label,changed in malformed.items():
                        cases[label]=bytearray(original[:12+document_length]+struct.pack('<i',len(changed))+changed+original[-64:])
                    for label,bad in cases.items():
                        bad[-32:]=hashlib.sha256(bad[:-32]).digest()
                        broken=Path(str(path)+'.'+label); broken.write_bytes(bad)
                        output=Path(str(broken)+'.world')
                        run=subprocess.run([*args.adapter,'--replay',str(broken),'--output',str(output)],stdout=log,stderr=subprocess.STDOUT,timeout=90)
                        assert run.returncode==2 and not output.exists(), label
                    checks.append({'name':'native-captured-resource-replay','command':replay_command,'segments':len(segments),'nativeSegments':len(native),
                        'rejectedMalformed':list(cases),'traceSha256':identity.sha(path),'worldSha256':identity.sha(result),'worldBytes':len(world),
                        'hiddenSources':[str(original) for original,_ in hidden]})
                finally:
                    for original,moved in reversed(hidden): moved.rename(original)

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
                try: ImageGrab.grab(xdisplay=__import__('os').environ['DISPLAY']).save(str(args.output) + '.failure.png')
                except OSError: pass
                Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
                raise RuntimeError('Scenario desktop timeout: ' + json.dumps(read()))

            wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned desktop window')
            def place_window():
                driver.wait_placement(window)
                if args.review_width:
                    height = 600 if args.review_width == 800 else 850
                    driver.x.XResizeWindow(driver.display, window, args.review_width, height)
                    driver.x.XFlush(driver.display)
                    driver.wait_placement(window)
                    time.sleep(.35)

            place_window()

            def click(name):
                if driver.play_surface(window, read, wait, name): return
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
                if name in ('directory', 'seed', 'load-path', 'gameplay-path'): driver.advanced_setup(wait, click)
                click(name); driver.chord('Control_L', 'a')
                for char in value:
                    if char == '_': driver.chord('Shift_L', 'minus')
                    elif char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))

            def load(path, content_directory=args.content, scenario_setup=False):
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy'))
                enter('directory', str(Path(content_directory).resolve()) if content_directory else ''); enter('seed', '123')
                enter('load-path', str(path.resolve())); click('native-scenario' if scenario_setup else 'load')

            def playable(after=None):
                for _ in range(80):
                    state = wait(lambda s: s.get('ready') and (s.get('play') or {}).get('CanAct') and s.get('mapDrawn')
                        and (after is None or s['play']['Turn'] > after)
                        or (s.get('command') or {}).get('Interaction') is not None and bool(s.get('choices')))
                    interaction = (state.get('command') or {}).get('Interaction')
                    if interaction is None: return state
                    spec = interaction['Spec']
                    assert 'Loaded native' not in spec['Prompt'] and followup not in spec['Prompt'], 'Consumed load event executed again'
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

            def package_briefing(selected=0):
                question('native-parent'); enter('parent-path', str(parent_manifest.resolve())); click('accept')
                choose('native-locale', 1); choose('native-scenario', selected)
                for i, expected in enumerate(['\n'.join(opening)] + ([followup] if pair else [])):
                    event = question('scenario-load-decision')
                    assert event['prompt']['Description'] == expected, event['prompt']
                    if pair and not any(c['name'] == f'opening-{i}' for c in checks):
                        path = Path(str(args.output) + f'.opening-{i}.png')
                        time.sleep(.35)
                        subprocess.run(['import', '-window', str(window), str(path)], check=True, timeout=10)
                        checks.append({'name':f'opening-{i}', 'capture':identity.sha(path), 'text':expected})
                        scroll = read()['dispatchScroll']
                        assert scroll['offset'] == 0
                        if i == 0:
                            assert scroll['maximum'] > 0
                            box = scroll['area']
                            driver.move(window, box['x'] + box['width']/2, box['y'] + box['height']/2)
                            for _ in range(46):
                                driver.button(5, 1)
                                driver.button(5, 0)
                            wait(lambda s: s['dispatchScroll']['offset'] >= scroll['maximum'] - 1)
                            time.sleep(.35)
                            path = Path(str(args.output) + '.opening-bottom.png')
                            subprocess.run(['import', '-window', str(window), str(path)], check=True, timeout=10)
                            checks.append({'name':'opening-bottom', 'capture':identity.sha(path), 'distance':scroll['maximum']})
                    click('accept')
                    wait(lambda s: not isinstance(s.get('prompt'), dict) or s['prompt'].get('Description') != expected)
                return question('scenario-briefing')

            def semantic(state):
                play = state['play']
                return {key: play[key] for key in ('Turn', 'Year', 'Gold', 'Civilization', 'Ruler', 'RulerTitle', 'Research', 'Rates', 'Government')} | {
                    'units': [{key: row['Unit'][key] for key in ('Slot', 'Position', 'Type', 'MovesUsed', 'Damage', 'Orders', 'Home')}
                              for row in play['Units']],
                    'cities': [{key: row[key] for key in ('Slot', 'Name', 'Position', 'Size', 'FoodBox', 'ShieldBox', 'Production')}
                               for row in state['cities']['Records']]}

            def save(name='Loaded.SAV'):
                path=root/'storage'/name
                def signature():
                    try:
                        info=path.stat(); return info.st_ino,info.st_mtime_ns,info.st_size
                    except FileNotFoundError: return None
                previous=signature()
                click('save')
                # The last success message may still be visible while the asynchronous
                # save is in flight. Observe a fresh atomic replacement before reading.
                wait(lambda s:s.get('message','').startswith('Saved to ') and signature() is not None and signature()!=previous
                     and not any(item['open'] for item in s['menu']['save']))
                time.sleep(.3)
                return path.read_bytes()

            load(source); first = playable(); initial = save(); baseline = semantic(first)
            old_identity = first['play']['Observation']['Runtime']
            old_observer = first['play']['Observation']['Observer']['Value']
            checks.append({'name': 'existing-game-baseline', 'state': first})

            def script_selection():
                question('native-parent'); enter('parent-path', str(parent_manifest)); click('accept')
                choose('native-locale', 1); choose('native-scenario', 0); question('native-scripts')

            def finish_script_setup(enabled):
                choose('native-scripts', 0 if enabled else 1); question('scenario-load-decision'); click('accept')
                question('scenario-briefing'); click('accept')
                choose('scenario-civilization', old_observer); choose('scenario-difficulty', 2); choose('scenario-gender', 0)
                question('scenario-leader'); enter('leader', 'Script Pilot'); click('accept')

            if args.technology_task or args.creation_task or args.creation_event:
                task_kind = 'creation-event' if args.creation_event else 'creation' if args.creation_task else 'technology'
                command_magic = b'OC2CMD01' if args.creation_event else b'OC2CMD03' if args.creation_task else b'OC2CMD02'
                owner_magic = b'OC2OWN05' if args.creation_event else b'OC2OWN01'
                def held(state):
                    task=state.get('automation') or {}
                    return task.get('Paused')
                prompt_prefix = 'Receive an emissary' if args.creation_task or args.creation_event else 'Begin a revolution'
                reply_choice = 0 if (args.creation_task or args.creation_event) and args.creation_contact != 'refuse' else 1
                other = 2 if old_observer == 1 else 1
                task_source = ("""
return function(s)
  local r=scenario.identity().recipients[1]
  if s.phase=='start' then
    return {next='grant',data={},command='scenario.change-money civilization='..r.civilization..' amount=7'}
  elseif s.phase=='grant' then
    assert(s.previous.status=='Completed')
    return {next='after',data={},command='scenario.give-technology civilization=OTHER advance=54'}
  elseif s.phase=='after' then
    assert(s.previous.status=='Completed' and s.previous.result.result==1)
    return {next='done',data={},command='scenario.change-money civilization='..r.civilization..' amount=13'}
  else
    assert(s.previous.status=='Completed')
    return {done=true,data={}}
  end
end
""".replace('OTHER', str(other))).encode()
                if args.creation_task:
                    task_source = br"""
return function(s)
  local r=scenario.identity().recipients[1]
  if s.phase=='start' then
    return {next='create',data={},command='scenario.change-money civilization='..r.civilization..' amount=7'}
  elseif s.phase=='create' then
    assert(s.previous.status=='Completed')
    local page=scenario.units_page()
    assert(page.total==2 and page.next==nil)
    local unit
    for _,u in ipairs(page.items) do if u.owner==r.civilization then unit=u end end
    assert(unit)
    local locations='[[ '..unit.position.x..','..unit.position.y..' ]]'
    return {next='after',data={count=page.total},command='scenario.create-unit civilization='..r.civilization..
      ' type=0 locations="'..locations..'" veteran=true'}
  elseif s.phase=='after' then
    assert(s.previous.status=='Completed' and s.previous.result.result==1 and s.previous.result.invoked)
    local page=scenario.units_page()
    assert(page.total==s.data.count+1 and page.next==nil)
    local created=s.previous.result.unit
    local found
    for _,u in ipairs(page.items) do if u.target.slot==created.slot then found=u end end
    assert(found and found.target.token==created.token and found.owner==r.civilization and found.type==0)
    return {next='done',data={slot=created.slot,token=created.token,count=page.total},command='scenario.change-money civilization='..r.civilization..' amount=13'}
  else
    assert(s.previous.status=='Completed')
    local page=scenario.units_page()
    assert(page.total==s.data.count)
    local found
    for _,u in ipairs(page.items) do if u.target.slot==s.data.slot then found=u end end
    assert(found and found.target.token==s.data.token and found.type==0)
    return {done=true,data=s.data}
  end
end
"""
                if args.creation_event:
                    task_source=b'return function(s) return {done=true,data={}} end'
                    base['provenance']['license']='MIT AND LicenseRef-Original-Game-Data'
                    base['provenance']['notes'].append('Converted rules are local original-game test inputs, not redistributable catalogs.')
                    base['files']['rules']=put_source(parent,'rules.json',(root/'creation-event.json.rules.json').read_bytes())
                    base['compatibility']=put_source(parent,'mapping.json',(root/'creation-event.json.mapping.json').read_bytes())
                    event_catalog=json.loads((parent/'events.json').read_bytes())
                    event_catalog['events'].extend(json.loads((root/'creation-event.json').read_bytes())['events'])
                    base['files']['events']=put_source(parent,'events.json',event_catalog)
                catalog = {'format':'openciv2-scenario-scripts/1', 'tasks':[
                    {'id':'task.'+task_kind,'api':1,'execution':'steps','stateVersion':1,
                     'source':put_source(parent,task_kind+'.lua',task_source), 'read':['units'] if args.creation_task else [],
                     'operations':[] if args.creation_event else ['scenario.change-money','scenario.create-unit' if args.creation_task else 'scenario.give-technology'], 'recipients':[old_observer]}]}
                base['scenarios'][0]['scripts'] = put_source(parent,'scripts.json',catalog)
                put_source(parent,'content.json',base); overlay['base']['sha256'] = identity.sha(parent_manifest)
                put_source(leaf,'content.json',overlay)
                scripted_fixture = {str(p.relative_to(root)):identity.sha(p) for directory in (parent,leaf) for p in directory.iterdir()}
                click('new-game'); load(package,scenario_setup=True); script_selection(); finish_script_setup(True)
                pending = wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt','').startswith(prompt_prefix)
                    and (s.get('choices',{}).get('1') or {}).get('enabled') and s['commandState']['save']['enabled'])
                click('script.pause')
                wait(held)
                if args.creation_contact == 'intelligence':
                    pending=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==pending['command']['Interaction']['Id']
                        and (s.get('choices',{}).get('2') or {}).get('enabled'))
                    driver.click(window,pending['choices']['2'])
                    pending=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt','').startswith('Intelligence:')
                        and (s.get('choices',{}).get('0') or {}).get('enabled') and s['commandState']['save']['enabled'])
                    checks.append({'name':'creation-task-prepared-intelligence','state':pending})
                image = save('Single-Scenario.oc2save')
                retained = grant_checkpoint_state(image,owner_magic,command_magic)
                pending_path = root/f'{task_kind}-pending.oc2save'; pending_path.write_bytes(image)
                Path(str(args.output)+'.pending.oc2save').write_bytes(image)
                prompt = pending['command']['Interaction']; gold = pending['play']['Gold']
                government = pending['play']['Government']['Id']
                assert args.creation_task or args.creation_event or government != 0
                expected_government = government if args.creation_task or args.creation_event else 0
                if args.creation_task or args.creation_event: assert len(pending['play']['Units']) == 2
                def event_summary(image, expected_owner):
                    state=grant_checkpoint_state(image,expected_owner,command_magic)
                    world_path=root/'event-world.oc2world'; world_path.write_bytes(state[2])
                    result=subprocess.run(['dotnet',str(args.probe),'--native-event-summary',str(world_path)],check=True,capture_output=True,text=True)
                    return json.loads(result.stdout)
                if args.creation_event:
                    initial_event=event_summary(image,owner_magic)
                    assert initial_event['Consumed']==[True,False] and len(initial_event['Units'])==3
                    assert initial_event['Gold'][old_observer]==gold
                    checks.append({'name':'creation-event-allocation-before-tail','summary':initial_event,'ownerVersion':owner_version(image)})
                checks.append({'name':f'{task_kind}-task-private-choice-checkpoint','state':read(),
                    'worldSha256':hashlib.sha256(retained[2]).hexdigest()})

                damaged = root/f'{task_kind}-damaged.oc2save'; bad_image = bytearray(image); bad_image[-1] ^= 1; damaged.write_bytes(bad_image)
                click('new-game'); load(damaged)
                wait(lambda s:s.get('kind')=='new-game-setup' and 'Could not start' in s.get('message',''))
                click('return')
                unchanged = wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==prompt['Id'])
                assert unchanged['play']['Gold']==gold
                click('new-game'); load(pending_path); question('resume-scenario-scripts'); click('cancel-setup')
                wait(lambda s:s.get('kind')=='new-game-setup' and not s.get('busy')); click('return')
                unchanged = wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==prompt['Id'])
                assert grant_checkpoint_state(save('Single-Scenario.oc2save'),owner_magic,command_magic)==retained
                checks.append({'name':f'{task_kind}-task-rejected-load-preserves-choice','state':unchanged})

                legacy_path=root/f'{task_kind}-legacy.oc2save'; legacy_path.write_bytes(scenario_checkpoint(image))
                click('new-game'); load(legacy_path); question('resume-scenario-scripts'); click('accept')
                legacy=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==prompt['Id']
                    and held(s) and s['commandState']['save']['enabled'])
                upgraded=save('Single-Loaded.oc2save')
                Path(str(args.output)+'.legacy-upgraded.oc2save').write_bytes(upgraded)
                upgraded_retained=grant_checkpoint_state(upgraded,owner_magic,command_magic)
                # The old envelope has no resources: upgrading recaptures those inputs.
                # Require exact engine/task/view preservation, then compare all resources
                # as well for every subsequent source-free OC2DSK03 restoration.
                assert upgraded_retained[:-1]==retained[:-1], [i for i,(a,b) in enumerate(zip(upgraded_retained,retained)) if a!=b]
                checks.append({'name':f'{task_kind}-task-legacy-checkpoint-upgrade','state':legacy,
                    'sameResourceEncoding':upgraded_retained[-1]==retained[-1]})
                driver.close_window(window); assert process.wait(timeout=10)==0
                replay_recording(replay_path)
                removed=[]
                for original in (parent,leaf,args.content,scenario_dir):
                    moved=original.with_name(original.name+'-removed'); original.rename(moved); removed.append(original)
                source.unlink()
                observation.unlink()
                replay_path=Path(str(args.output)+f'.{task_kind}-cold.replay').resolve()
                command=command.copy(); command[command.index('--record')+1]=str(replay_path)
                startup=[*command,'--game','loaded','--classic-content',str(args.content),'--load-save',str(pending_path),'--seed','999']
                process=subprocess.Popen(startup,stdout=log,stderr=subprocess.STDOUT)
                question('resume-scenario-scripts'); window=driver.window_for(process.pid)
                assert window is not None; place_window(); click('accept')
                cold = wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==prompt['Id']
                    and (s.get('choices',{}).get(str(reply_choice)) or {}).get('enabled') and held(s))
                assert cold['command']['Interaction']==prompt and cold['play']['Gold']==gold
                assert cold['cursor']==pending['cursor']
                assert grant_checkpoint_state(save('Single-Loaded.oc2save'),owner_magic,command_magic)==retained
                assert not any(path.exists() for path in removed)
                wait(lambda s:s.get('mapDrawn')); time.sleep(.3)
                subprocess.run(['import','-window',str(window),str(args.output)+f'.{task_kind}-restored.png'],check=True,timeout=10)
                checks.append({'name':f'{task_kind}-task-cold-restore-without-sources','state':cold,'command':startup})

                driver.click(window,cold['choices'][str(reply_choice)])
                if (args.creation_task or args.creation_event) and args.creation_contact != 'refuse':
                    previous_id=prompt['Id']; gifted=False; saw_audience=False
                    for decision_index in range(16):
                        decision=wait(lambda s:s.get('ready') and s['commandState']['save']['enabled'] and
                            (not (s.get('command') or {}).get('Interaction') or s['command']['Interaction']['Id']!=previous_id))
                        interaction=(decision.get('command') or {}).get('Interaction')
                        if interaction is None or args.creation_event and interaction['Spec']['Prompt']=='Creation event tail 世界': break
                        previous_id=interaction['Id']; title=interaction['Spec']['Prompt']
                        nested_image=save('Single-Loaded.oc2save')
                        nested_path=root/f'creation-contact-{decision_index}.oc2save'; nested_path.write_bytes(nested_image)
                        Path(str(args.output)+f'.contact-{decision_index}.oc2save').write_bytes(nested_image)
                        nested_retained=grant_checkpoint_state(nested_image,owner_magic,command_magic)
                        click('new-game')
                        wait(lambda s:s.get('kind')=='new-game-setup' and not s.get('busy'))
                        enter('directory',''); enter('seed','invalid'); enter('load-path',str(nested_path)); click('load')
                        question('resume-scenario-scripts'); click('accept')
                        decision=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==previous_id
                            and s['commandState']['save']['enabled'] and held(s)
                            and all((s.get('choices',{}).get(str(value)) or {}).get('enabled') for value in interaction['Spec']['Choices']))
                        assert decision['command']['Interaction']==interaction
                        assert grant_checkpoint_state(save('Single-Loaded.oc2save'),owner_magic,command_magic)==nested_retained
                        assert decision['play']['Gold']==gold and len(decision['play']['Units'])==2
                        assert not any(path.exists() for path in removed)
                        wait(lambda s:s.get('mapDrawn')); time.sleep(.3)
                        subprocess.run(['import','-window',str(window),str(args.output)+f'.contact-{decision_index}.png'],check=True,timeout=10)
                        checks.append({'name':'creation-task-nested-choice-restoration','state':decision,'index':decision_index,
                            'worldSha256':hashlib.sha256(nested_retained[2]).hexdigest()})
                        if title.startswith('Receive an emissary'): reply=0
                        elif title.startswith(('Give ','Accept peace','Accept a ceasefire')) or ' also demand ' in title:
                            reply=next(option['Value'] for option in interaction['Spec']['Options'] if option['Label']=='Accept')
                        elif title.startswith('Speak with'):
                            saw_audience=True; reply=0 if gifted else 8
                        elif title.startswith('Offer a gift'): reply=2
                        elif title=='Choose gold to give':
                            assert not gifted, 'The creation encounter must give gold only once'
                            reply=50; gifted=True; gold-=50
                        else: reply=interaction['Spec']['Choices'][0]
                        assert decision['choices'][str(reply)]['enabled'], (title,reply)
                        driver.click(window,decision['choices'][str(reply)])
                    else: raise AssertionError('Creation contact exceeded its decision budget')
                    assert gifted and saw_audience, 'The encounter must reach the audience and commit its gift'
                if args.creation_event:
                    event_text=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt')=='Creation event tail 世界'
                        and (s.get('choices',{}).get('0') or {}).get('enabled') and s['commandState']['save']['enabled'])
                    assert event_text['play']['Gold']==gold+31
                    text_image=save('Single-Loaded.oc2save'); text_path=root/'creation-event-text.oc2save'; text_path.write_bytes(text_image)
                    Path(str(args.output)+'.event-text.oc2save').write_bytes(text_image)
                    text_retained=grant_checkpoint_state(text_image,b'OC2OWN02',command_magic)
                    text_summary=event_summary(text_image,b'OC2OWN02')
                    assert text_summary['Consumed']==[True,False] and text_summary['Units']==initial_event['Units']
                    text_prompt=event_text['command']['Interaction']
                    click('new-game'); load(text_path,content_directory=''); question('resume-scenario-scripts'); click('accept')
                    restored_text=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==text_prompt['Id']
                        and (s.get('choices',{}).get('0') or {}).get('enabled') and s['commandState']['save']['enabled'])
                    assert restored_text['command']['Interaction']==text_prompt and restored_text['play']['Gold']==gold+31
                    assert grant_checkpoint_state(save('Single-Loaded.oc2save'),b'OC2OWN02',command_magic)==text_retained
                    wait(lambda s:s.get('mapDrawn')); time.sleep(.3)
                    subprocess.run(['import','-window',str(window),str(args.output)+'.event-text.png'],check=True,timeout=10)
                    checks.append({'name':'creation-event-late-tail-and-text-restoration','state':restored_text,'summary':text_summary,'ownerVersion':'OC2OWN02'})
                    driver.click(window,restored_text['choices']['0']); completed=playable()
                    done=save('Single-Loaded.oc2save'); done_path=root/'creation-event-completed.oc2save'; done_path.write_bytes(done)
                    Path(str(args.output)+'.completed.oc2save').write_bytes(done)
                    done_summary=event_summary(done,b'OC2OWN01')
                    assert done_summary['Consumed']==[True,True] and done_summary['Units']==initial_event['Units']
                    done_retained=grant_checkpoint_state(done,b'OC2OWN01',command_magic)
                    click('new-game'); load(done_path,content_directory=''); question('resume-scenario-scripts'); click('accept')
                    final=playable()
                    assert semantic(final)==semantic(completed)
                    assert grant_checkpoint_state(save('Single-Loaded.oc2save'),b'OC2OWN01',command_magic)==done_retained
                    assert not any(path.exists() for path in removed)
                    checks.append({'name':'creation-event-consumed-after-text-once','state':final,'summary':done_summary,'ownerVersion':'OC2OWN01'})
                else:
                    accepted = wait(lambda s:not (s.get('command') or {}).get('Interaction') and held(s)
                        and s['commandState']['save']['enabled'] and s['play']['Government']['Id']==expected_government)
                    assert accepted['play']['Gold']==gold
                    accepted_image=save('Single-Loaded.oc2save'); accepted_path=root/f'{task_kind}-accepted.oc2save'; accepted_path.write_bytes(accepted_image)
                    Path(str(args.output)+'.accepted.oc2save').write_bytes(accepted_image)
                    accepted_retained=grant_checkpoint_state(accepted_image,owner_magic,command_magic)
                    click('new-game')
                    wait(lambda s:s.get('kind')=='new-game-setup' and not s.get('busy'))
                    enter('directory',''); enter('seed','invalid'); enter('load-path',str(accepted_path.resolve())); click('load')
                    question('resume-scenario-scripts'); click('accept')
                    resumed = wait(lambda s:s.get('ready') and held(s) and s['commandState']['save']['enabled'])
                    assert not (resumed.get('command') or {}).get('Interaction') and resumed['play']['Government']['Id']==expected_government
                    assert resumed['play']['Gold']==gold
                    assert grant_checkpoint_state(save('Single-Loaded.oc2save'),owner_magic,command_magic)==accepted_retained
                    checks.append({'name':f'{task_kind}-task-accepted-result-restoration','state':resumed})
                    click('script.pause')
                    completed=wait(lambda s:(s.get('automation') or {}).get('Status') in ('Completed','Scenario task failed') and s['commandState']['save']['enabled'])
                    if completed['automation']['Status'] != 'Completed':
                        Path(str(args.output)+'.failed-task.oc2save').write_bytes(save('Single-Loaded.oc2save'))
                        raise AssertionError('Scenario task failed; retained its checkpoint for diagnosis')
                    assert completed['play']['Gold']==gold+13 and completed['play']['Government']['Id']==expected_government
                    done=save('Single-Loaded.oc2save'); done_path=root/f'{task_kind}-completed.oc2save'; done_path.write_bytes(done)
                    Path(str(args.output)+'.completed.oc2save').write_bytes(done)
                    final_retained=grant_checkpoint_state(done,owner_magic,command_magic)
                    click('new-game'); load(done_path); question('resume-scenario-scripts'); click('accept')
                    final=wait(lambda s:s.get('ready') and (s.get('automation') or {}).get('Status')=='Completed' and s['commandState']['save']['enabled'])
                    assert semantic(final)==semantic(completed)
                    assert grant_checkpoint_state(save('Single-Loaded.oc2save'),owner_magic,command_magic)==final_retained
                    assert not any(path.exists() for path in removed)
                    checks.append({'name':f'{task_kind}-task-later-effect-and-terminal-reload-once','state':final,
                        'worldSha256':hashlib.sha256(final_retained[2]).hexdigest()})


            if not args.player_steps and not args.technology_task and not args.creation_task and not args.creation_event:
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
                assert 'Briefing from fixture.base' in brief['prompt']['ScenarioSummary']
                assert 'scenario.campaign' in brief['prompt']['ScenarioSummary'] and '17/10' in brief['prompt']['ScenarioSummary']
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
                if args.review_width:
                    assert 'scenario.fallback' in generic['prompt']['ScenarioSummary']
                    time.sleep(.35)
                    subprocess.run(['import', '-window', str(window), str(args.output) + '.generic.png'], check=True, timeout=10)
                click('cancel-setup'); wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy')); click('return'); playable()
                checks.append({'name':'native-generic-fallback','briefing':generic})

                click('new-game'); load(package, scenario_setup=True); package_briefing(); click('accept')
                choose('scenario-civilization', old_observer); choose('scenario-difficulty', 2); choose('scenario-gender', 0)
                question('scenario-leader'); enter('leader', 'Native Pilot'); click('accept'); loaded = playable()
                completed = save('Single-Scenario.oc2save')
                # Plain desktop manual saves retain owner, view and resources.
                # The turn autosave below uses the scenario capsule.
                assert completed.startswith(b'OC2DNC01'), completed[:8]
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
                assert save('Single-Scenario.oc2save') == completed
                checks.append({'name':'invalid-native-capsule-preserves-game','state':returned})
                parent.rename(root / 'removed-parent'); leaf.rename(root / 'removed-leaf')
                click('new-game'); load(capsule); resumed = playable()
                assert semantic(resumed) == semantic(loaded)
                assert save('Single-Loaded.oc2save').startswith(b'OC2DNC01')
                assert not parent.exists() and not leaf.exists()
                checks.append({'name':'native-save-resume-without-mounts','state':resumed})
                click('end'); continued = playable(after=resumed['play']['Turn'])
                autos = list((root / 'storage').glob('*Auto*.oc2save'))
                assert autos and all(p.read_bytes().startswith(b'OC2SCN01') for p in autos)
                checks.append({'name':'native-human-ai-round-and-autosave','state':continued})
                if args.scenario_scripts:
                    (root / 'removed-parent').rename(parent); (root / 'removed-leaf').rename(leaf)
                    if args.scenario_values:
                        baseline=identity.ROOT/'data/gameplay/classic-mge-5.4.0f'
                        gameplay=json.loads((baseline/'gameplay.json').read_bytes())
                        for path in [baseline/'gameplay.json', baseline/'behaviors.json', *[baseline/source['path'] for source in gameplay['components'].values()]]:
                            inputs[str(path)]=identity.sha(path)
                        for source in gameplay['components'].values():
                            put_source(parent,source['path'],(baseline/source['path']).read_bytes())
                        behavior=json.loads((baseline/'behaviors.json').read_bytes())
                        behavior.update(format='openciv2-rule-behaviors/2',scenario={'version':3,'variables':[
                            {'id':'campaign.open','initial':False},{'id':'campaign.phase','initial':0}]})
                        gate={'scenarioEquals':{'id':'campaign.open','value':True}}
                        behavior['requirements']['terrain.fortress.technology']={'all':[behavior['requirements']['terrain.fortress.technology'],gate]}
                        bank=next(row for row in behavior['buildings'] if row['building']=='building.bank')
                        bank['dependencies']={'all':[bank['dependencies'],gate]}
                        behavior['modifiers']['unit.naval.nuclear-movement']={'when':{'scenarioAtLeast':{'id':'campaign.phase','value':2}},'then':2,'otherwise':0}
                        gameplay.update(format='openciv2-gameplay/2',id='fixture.scenario-values',mode='custom',hooks=[],
                                        behaviors=put_source(parent,'behaviors.json',behavior))
                        base['gameplay']=put_source(parent,'gameplay.json',gameplay)
                    script = b"""
local r=scenario.identity().recipients[1]
local function money(amount)
  local c=scenario.command('scenario.change-money civilization='..r.civilization..' amount='..amount)
  while c.status=='Pending' do scenario.wait(); c=scenario.result(c.id) end
  assert(c.status=='Completed')
end
local hidden=scenario.units_page(); assert(hidden.total>0)
money(7)
local choice=ui.choose(r.participant,{prompt='Private package branch',options={{id='go',label='Go'},{id='stay',label='Stay'}}})
if choice.choice=='go' then money(13) end
scenario.log('HIDDEN SCENARIO OUTPUT MUST NOT REACH THE PLAYER')
"""
                    if args.scenario_values:
                        script=script.replace(b'money(7)', b"""local page=scenario.variables_page(); assert(page.items[1].value==false and page.items[2].value==0)
local c=scenario.command('scenario.set-boolean name=campaign.open value=true')
while c.status=='Pending' do scenario.wait(); c=scenario.result(c.id) end
assert(c.status=='Completed' and c.result.changed and page.items[1].value==false)
money(7)""")
                    source_desc = put_source(parent, 'task.lua', script)
                    catalog = {'format':'openciv2-scenario-scripts/1','tasks':[
                        {'id':'task.branch','api':1,'source':source_desc,'read':['units'],
                         'operations':['scenario.change-money','scenario.dialog'],'recipients':list(range(1,8))},
                        {'id':'task.background','api':1,'source':put_source(parent,'background.lua',b"scenario.wait(); scenario.log('PRIVATE BACKGROUND')"),
                         'read':[],'operations':[],'recipients':[]}]}
                    if args.scenario_values:
                        catalog['tasks'][0]['read'].append('variables')
                        catalog['tasks'][0]['operations'] += ['scenario.set-boolean','scenario.set-integer']
                    base['scenarios'][0]['scripts'] = put_source(parent, 'scripts.json', catalog)
                    put_source(parent, 'content.json', base); overlay['base']['sha256'] = identity.sha(parent_manifest)
                    put_source(leaf, 'content.json', overlay)
                    scripted_fixture = {str(p.relative_to(root)):identity.sha(p) for directory in (parent,leaf) for p in directory.iterdir()}

                    (parent / 'task.lua').write_bytes(b'changed source')
                    click('new-game'); load(package, scenario_setup=True)
                    question('native-parent'); enter('parent-path', str(parent_manifest)); click('accept')
                    wait(lambda s: s.get('kind')=='new-game-setup' and 'Could not start' in s.get('message',''))
                    click('return'); unchanged=playable()
                    assert unchanged['play']['Observation']['Runtime']==continued['play']['Observation']['Runtime']
                    (parent / 'task.lua').write_bytes(script)
                    checks.append({'name':'changed-script-preserves-owner','state':unchanged})

                    click('new-game'); load(package, scenario_setup=True); script_selection(); click('cancel-setup')
                    wait(lambda s: s.get('kind')=='new-game-setup' and not s.get('busy')); click('return'); unchanged=playable()
                    assert unchanged['play']['Observation']['Runtime']==continued['play']['Observation']['Runtime']
                    checks.append({'name':'script-activation-cancel-preserves-owner','state':unchanged})

                    click('new-game'); load(package, scenario_setup=True); script_selection(); finish_script_setup(False)
                    recovery=playable(); assert recovery['automation'] is None and recovery['commandState']['save']['enabled']
                    assert recovery['scenarioScripts']=={'declared':2,'enabled':False}
                    assert save('Single-Scenario.oc2save').startswith(b'OC2DNC01')
                    checks.append({'name':'explicit-script-recovery','state':recovery})

                    autos_before={p.name:p.read_bytes() for p in (root/'storage').glob('*Auto*.oc2save')}
                    click('new-game'); load(package, scenario_setup=True); script_selection(); finish_script_setup(True)
                    prompt=wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt')=='Private package branch'
                                and bool(s.get('choices')))
                    assert not prompt['commandState']['save']['enabled'] and not prompt['commandState']['script.start']['enabled']
                    if args.scenario_values: assert 'campaign.open' not in json.dumps(prompt) and 'campaign.phase' not in json.dumps(prompt)
                    gold=prompt['play']['Gold']; interaction=prompt['command']['Interaction']['Id']
                    subprocess.run(['import','-window',str(window),str(args.output)+'.script-choice.png'],check=True,timeout=10)
                    parent.rename(root/'script-sources-removed'); leaf.rename(root/'script-leaf-removed')
                    click('script.pause'); wait(lambda s: (s.get('automation') or {}).get('Paused'))
                    driver.click(window, read()['choices']['0'])
                    paused=wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id')!=interaction
                                and (s.get('automation') or {}).get('Paused'))
                    assert paused['play']['Gold']==gold
                    click('script.pause')
                    finished=wait(lambda s: (s.get('automation') or {}).get('Status')=='Completed')
                    assert finished['play']['Gold']==gold+13 and not finished['commandState']['save']['enabled']
                    assert 'HIDDEN' not in json.dumps(finished) and 'PRIVATE BACKGROUND' not in json.dumps(finished)
                    checks.append({'name':'declared-private-branch-pause-resume','state':finished})
                    playable(); click('end'); after_script=playable(after=finished['play']['Turn'])
                    assert {p.name:p.read_bytes() for p in (root/'storage').glob('*Auto*.oc2save')}==autos_before
                    checks.append({'name':'scripted-owner-preserves-existing-autosaves','state':after_script})
                    (root/'script-sources-removed').rename(parent); (root/'script-leaf-removed').rename(leaf)
                    click('new-game'); load(package, scenario_setup=True); script_selection(); finish_script_setup(True)
                    pending=wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt')=='Private package branch'
                                 and bool(s.get('choices')))
                    click('script.cancel')
                    cancelled=wait(lambda s: (s.get('automation') or {}).get('Status')=='Cancelled'
                                   and not (s.get('command') or {}).get('Interaction'))
                    assert cancelled['play']['Gold']==pending['play']['Gold'] and not cancelled['commandState']['save']['enabled']
                    assert not cancelled['commandState']['script.start']['enabled'] and not cancelled['commandState']['script.cancel']['enabled']
                    checks.append({'name':'cancel-declared-task-prompt-preserves-prefix','state':cancelled})

                    step_script = JOINT_SCENARIO_SOURCE
                    if args.scenario_values:
                        step_script=step_script.replace(b"if s.phase=='start' then", b"""if s.phase=='start' then
    local page=scenario.variables_page(); assert(page.items[1].value==false and page.items[2].value==0)
    return {next='money',data={},command='scenario.set-boolean name=campaign.open value=true'}
  elseif s.phase=='money' then
    assert(s.previous.status=='Completed' and scenario.variables_page().items[1].value==true)""")
                        step_script=step_script.replace(b"next='done'", b"next='phase'")
                        step_script=step_script.replace(b"  else\n    assert(s.previous.status=='Completed')", b"""  elseif s.phase=='phase' then
    assert(s.previous.status=='Completed' and scenario.variables_page().items[2].value==0)
    return {next='done',data={},command='scenario.set-integer name=campaign.phase value=2'}
  else
    assert(scenario.variables_page().items[1].value==true and scenario.variables_page().items[2].value==2)
    assert(s.previous.status=='Completed')""")
                    catalog['tasks'][0]['source']=put_source(parent,'task.lua',step_script)
                    catalog['tasks'][1]['source']=put_source(parent,'background.lua',b'return function(s) return {done=true,data={}} end')
                    for task in catalog['tasks']: task.update(execution='steps',stateVersion=1)
                    # A real turn-entry event runs after the declared steps have completed.
                    event_catalog=json.loads((parent/'events.json').read_bytes())
                    event_catalog['events'].append({'id':'event.turn.checkpoint','trigger':{'type':'turn','turn':recovery['play']['Turn']+1},
                        'once':True,'actions':{'changeTreasury':{'receiver':{'civilizationSlot':old_observer},'amount':31},
                        'showText':{'lines':['Saved turn event 世界']}}})
                    if args.scenario_grants:
                        event_catalog['events'][-1]['actions']['grantTechnology'] = {
                            'receiver':{'civilizationSlot':2 if old_observer==1 else 1}, 'technology':'advance.monarchy'}
                    base['files']['events']=put_source(parent,'events.json',event_catalog)
                    base['scenarios'][0]['scripts']=put_source(parent,'scripts.json',catalog)
                    put_source(parent,'content.json',base); overlay['base']['sha256']=identity.sha(parent_manifest)
                    put_source(leaf,'content.json',overlay)
                    scripted_fixture.update({'steps/'+str(p.relative_to(root)):identity.sha(p) for directory in (parent,leaf) for p in directory.iterdir()})
                    click('new-game'); load(package,scenario_setup=True); script_selection(); finish_script_setup(True)
                    pending=wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt')=='Saved package branch'
                                 and bool(s.get('choices')) and s['commandState']['save']['enabled'])
                    click('script.pause'); wait(lambda s: (s.get('automation') or {}).get('Paused'))
                    chosen, _ = driver.save_decision(window, wait, root / 'storage')
                    checkpoint = chosen.read_bytes(); assert scenario_checkpoint(checkpoint).startswith(b'OC2DSK01')
                    checks.append({'name':'ctrl-s-cancel-write-failure-retry','sha256':identity.sha(chosen)})
                    saved=root/'task-pending.oc2save'; saved.write_bytes(checkpoint)
                    gold=pending['play']['Gold']; prompt_id=pending['command']['Interaction']['Id']
                    if args.scenario_values:
                        pending_values=scenario_values(checkpoint)
                        assert pending_values['revision']==1 and pending_values['values']=={'campaign.open':True,'campaign.phase':0}
                        Path(str(args.output)+'.pending.oc2save').write_bytes(checkpoint)
                        checks.append({'name':'declared-values-pending-checkpoint','values':pending_values})
                    checks.append({'name':'desktop-step-save-pending-choice','state':read()})

                    corrupt=root/'task-corrupt.oc2save'; damaged=bytearray(checkpoint); damaged[-1]^=1; corrupt.write_bytes(damaged)
                    click('new-game'); load(corrupt)
                    wait(lambda s:s.get('kind')=='new-game-setup' and 'Could not start' in s.get('message',''))
                    click('return'); same=wait(lambda s:s.get('ready') and s.get('command',{}).get('Interaction') is not None)
                    assert same['command']['Interaction']['Id']==prompt_id and same['play']['Gold']==gold
                    click('new-game'); load(saved); question('resume-scenario-scripts'); click('cancel-setup')
                    wait(lambda s:s.get('kind')=='new-game-setup' and not s.get('busy')); click('return')
                    same=wait(lambda s:s.get('ready') and s.get('command',{}).get('Interaction') is not None)
                    assert same['command']['Interaction']['Id']==prompt_id and same['play']['Gold']==gold
                    checks.append({'name':'desktop-step-rejected-load-preserves-owner','state':same})

                    parent.rename(root/'step-parent-removed'); leaf.rename(root/'step-leaf-removed')
                    click('new-game'); load(saved); question('resume-scenario-scripts'); click('accept')
                    resumed=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt')=='Saved package branch'
                                 and (s.get('choices',{}).get('0') or {}).get('enabled') and (s.get('automation') or {}).get('Paused'))
                    assert resumed['play']['Gold']==gold and resumed['command']['Interaction']['Id']==prompt_id
                    assert resumed['cursor']==pending['cursor']
                    checks.append({'name':'desktop-step-restore-pending-without-mounts','state':resumed})
                    subprocess.run(['import','-window',str(window),str(args.output)+'.restored-choice.png'],check=True,timeout=10)
                    driver.click(window,resumed['choices']['0'])
                    wait(lambda s:not (s.get('command') or {}).get('Interaction') and (s.get('automation') or {}).get('Paused'))
                    accepted=save('Single-Loaded.oc2save'); accepted_path=root/'task-accepted.oc2save'; accepted_path.write_bytes(accepted)
                    if args.scenario_values:
                        assert scenario_values(accepted)==pending_values
                        Path(str(args.output)+'.accepted.oc2save').write_bytes(accepted)
                        checks.append({'name':'declared-values-accepted-checkpoint','values':scenario_values(accepted)})
                    click('new-game'); load(accepted_path); question('resume-scenario-scripts'); click('accept')
                    accepted_state=wait(lambda s:s.get('ready') and (s.get('automation') or {}).get('Paused') and s['commandState']['save']['enabled'])
                    assert accepted_state['play']['Gold']==gold and not (accepted_state.get('command') or {}).get('Interaction')
                    click('script.pause'); finished=wait(lambda s:(s.get('automation') or {}).get('Status')=='Completed')
                    assert finished['play']['Gold']==gold+13 and finished['commandState']['save']['enabled']
                    checks.append({'name':'desktop-step-accepted-branch-runs-once','state':finished})
                    done=save('Single-Loaded.oc2save'); done_path=root/'task-complete.oc2save'; done_path.write_bytes(done)
                    if args.scenario_values:
                        values=scenario_values(done)
                        assert values['revision']==2 and values['values']=={'campaign.open':True,'campaign.phase':2}
                        Path(str(args.output)+'.complete.oc2save').write_bytes(done)
                        checks.append({'name':'declared-values-completed-checkpoint','values':values})
                    click('new-game'); load(done_path); question('resume-scenario-scripts'); click('accept')
                    complete=wait(lambda s:s.get('ready') and (s.get('automation') or {}).get('Status')=='Completed')
                    assert complete['play']['Gold']==gold+13 and complete['commandState']['save']['enabled']
                    checks.append({'name':'desktop-step-complete-restoration','state':complete})
                    click('end')
                    for _ in range(80):
                        event=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Spec')
                                   and any(box and box.get('enabled') and box.get('height',0)>0 for box in s.get('choices',{}).values()))
                        interaction=event['command']['Interaction']
                        if interaction['Spec']['Prompt']=='Saved turn event 世界': break
                        if args.scenario_grants and interaction['Spec']['Prompt'].startswith('Begin a revolution'):
                            grant_id=interaction['Id']; grant_spec=interaction['Spec']; grant_gold=event['play']['Gold']
                            assert grant_spec['Choices']==[0,1] and event['commandState']['save']['enabled']
                            grant_image=save('Single-Loaded.oc2save'); assert owner_version(grant_image)=='OC2OWN03'
                            grant_path=root/'grant-pending.oc2save'; grant_path.write_bytes(grant_image)
                            Path(str(args.output)+'.grant-pending.oc2save').write_bytes(grant_image)
                            if args.scenario_values: assert scenario_values(grant_image)==values
                            checks.append({'name':'desktop-nested-grant-save-pending','state':event,'ownerVersion':owner_version(grant_image)})
                            click('new-game'); load(grant_path); question('resume-scenario-scripts'); click('accept')
                            grant_restored=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==grant_id
                                and (s.get('choices',{}).get('1') or {}).get('enabled'))
                            assert grant_restored['command']['Interaction']['Spec']==grant_spec
                            assert grant_restored['play']['Gold']==grant_gold and grant_restored['cursor']==event['cursor']
                            assert grant_checkpoint_state(save('Single-Loaded.oc2save'))==grant_checkpoint_state(grant_image)
                            wait(lambda s:s.get('mapDrawn') and ((s.get('command') or {}).get('Interaction') or {}).get('Id')==grant_id)
                            time.sleep(.3)
                            subprocess.run(['import','-window',str(window),str(args.output)+'.restored-grant.png'],check=True,timeout=10)
                            checks.append({'name':'desktop-nested-grant-restore-without-mounts','state':grant_restored})
                            driver.click(window,grant_restored['choices']['1'])
                            wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')!=grant_id)
                            continue
                        spec=interaction['Spec']; choice=spec['DefaultChoice'] if spec['DefaultChoice'] is not None else spec['Choices'][0]
                        driver.click(window,event['choices'][str(choice)])
                        wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')!=interaction['Id'])
                    else: raise RuntimeError('Turn event did not reach its checkpoint')
                    assert event['commandState']['save']['enabled']
                    event_id=interaction['Id']; event_gold=event['play']['Gold']
                    event_image=save('Single-Loaded.oc2save'); event_path=root/'turn-event.oc2save'; event_path.write_bytes(event_image)
                    if args.scenario_grants:
                        Path(str(args.output)+'.turn-event.oc2save').write_bytes(event_image)
                        assert 'grant_path' in locals(), 'Turn event skipped the required Great Library government choice'
                        assert owner_version(event_image)=='OC2OWN02'
                        assert event['play']['Government']['Id']==0
                        checks.append({'name':'desktop-nested-grant-continues-to-text','state':event,'ownerVersion':owner_version(event_image)})
                    if args.scenario_values:
                        assert scenario_values(event_image)==values
                        checks.append({'name':'declared-values-turn-event-checkpoint','values':scenario_values(event_image)})
                    checks.append({'name':'desktop-turn-event-save-pending','state':event})
                    event_ready=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==event_id
                                     and (s.get('choices',{}).get('0') or {}).get('enabled'))
                    def resume_event(state):
                        driver.click(window, state['choices']['0'])
                        # Do not let playable() select the old choice again
                        # while the desktop is still applying the first click.
                        wait(lambda s: s.get('play') and
                             ((s.get('command') or {}).get('Interaction') or {}).get('Id') != event_id)
                        return playable()
                    event_done=resume_event(event_ready)
                    click('new-game'); load(event_path); question('resume-scenario-scripts'); click('accept')
                    restored_event=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt')=='Saved turn event 世界'
                                        and (s.get('choices',{}).get('0') or {}).get('enabled'))
                    assert restored_event['command']['Interaction']['Id']==event_id and restored_event['play']['Gold']==event_gold
                    assert restored_event['commandState']['save']['enabled']
                    checks.append({'name':'desktop-turn-event-restore-without-mounts','state':restored_event})
                    wait(lambda s:s.get('mapDrawn') and ((s.get('command') or {}).get('Interaction') or {}).get('Id')==event_id)
                    time.sleep(.3)  # Let the native window present the observed restored scene.
                    subprocess.run(['import','-window',str(window),str(args.output)+'.restored-event.png'],check=True,timeout=10)
                    restored_done=resume_event(restored_event)
                    assert restored_done['play']['Gold']==event_done['play']['Gold'] and restored_done['play']['Turn']==event_done['play']['Turn']
                    assert restored_done['commandState']['save']['enabled']
                    checks.append({'name':'desktop-turn-event-resume-once','state':restored_done})
                    driver.close_window(window); assert process.wait(timeout=10)==0
                    if args.record_replay: replay_recording(replay_path)
                    observation.unlink()
                    if args.record_replay:
                        replay_path=Path(str(args.output)+'.cold.replay').resolve()
                        command=command.copy(); command[command.index('--record')+1]=str(replay_path)
                    startup=[*command,'--game','loaded','--classic-content',str(args.content.resolve()),'--load-save',str(grant_path if args.scenario_grants else saved),'--seed','999']
                    process=subprocess.Popen(startup,stdout=log,stderr=subprocess.STDOUT)
                    question('resume-scenario-scripts')
                    window=driver.window_for(process.pid)
                    if window is None: raise RuntimeError('No resumed desktop window')
                    place_window(); click('accept')
                    if args.scenario_grants:
                        cold=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==grant_id
                                  and (s.get('choices',{}).get('1') or {}).get('enabled'))
                        assert cold['command']['Interaction']['Spec']==grant_spec and cold['play']['Gold']==grant_gold
                        driver.click(window,cold['choices']['1'])
                        cold_event=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt')=='Saved turn event 世界'
                                       and (s.get('choices',{}).get('0') or {}).get('enabled'))
                        assert cold_event['play']['Gold']==event_gold and cold_event['play']['Government']['Id']==0
                        cold_done=resume_event(cold_event)
                        assert semantic(cold_done)==semantic(restored_done)
                        assert owner_version(save('Single-Loaded.oc2save'))=='OC2OWN01'
                        checks.append({'name':'desktop-nested-grant-fresh-process-resume-once','state':cold_done,'command':startup})
                    else:
                        cold=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt')=='Saved package branch'
                                  and (s.get('choices',{}).get('0') or {}).get('enabled') and (s.get('automation') or {}).get('Paused'))
                        assert cold['play']['Gold']==gold and cold['command']['Interaction']['Id']==prompt_id
                        driver.click(window,cold['choices']['0'])
                        wait(lambda s:not (s.get('command') or {}).get('Interaction') and (s.get('automation') or {}).get('Paused'))
                        click('script.pause'); cold_done=wait(lambda s:(s.get('automation') or {}).get('Status')=='Completed')
                        assert cold_done['play']['Gold']==gold+13
                        checks.append({'name':'desktop-step-fresh-process-launch-resume','state':cold_done,'command':startup})

            if args.player_steps:
                driver.close_window(window); assert process.wait(timeout=10)==0
                observation.unlink()
                catalog = {'format':'openciv2-scenario-scripts/1','tasks':[
                    {'id':'task.branch','api':1,'execution':'steps','stateVersion':1,
                     'source':put_source(parent,'task.lua',JOINT_SCENARIO_SOURCE),'read':['units'],
                     'operations':['scenario.change-money','scenario.dialog'],'recipients':list(range(1,8))},
                    {'id':'task.background','api':1,'execution':'steps','stateVersion':1,
                     'source':put_source(parent,'background.lua',b'return function(s) return {done=true,data={}} end'),
                     'read':[],'operations':[],'recipients':[]}]}
                base['scenarios'][0]['scripts']=put_source(parent,'scripts.json',catalog)
                put_source(parent,'content.json',base); overlay['base']['sha256']=identity.sha(parent_manifest)
                put_source(leaf,'content.json',overlay)
                scripted_fixture={str(p.relative_to(root)):identity.sha(p) for directory in (parent,leaf) for p in directory.iterdir()}
                player_source = root/'player-step.lua'
                player_source.write_text(r'''
return function(s)
  assert(scenario==nil and game.command==nil)
  if s.phase=='start' then
    local spec=[[{\"version\":1,\"kind\":\"choose\",\"prompt\":\"Saved player branch\",\"options\":[{\"id\":\"go\",\"label\":\"Go\"}]}]]
    return {next='done',data={visits=1},command='ui.dialog spec="'..spec..'"'}
  else
    assert(s.data.visits==1 and s.previous.status=='Completed' and s.previous.result.choice=='go')
    return {done=true,data=s.data}
  end
end
''')
                scripted_fixture['player-step.lua']=identity.sha(player_source)
                for extra, expected in [(['--steps','0'],'positive state version'), (['--steps','1','--record',str(root/'rejected.replay')],'recording is not supported')]:
                    rejected=subprocess.run([*args.adapter,'--script',str(player_source),*extra],capture_output=True,text=True,timeout=30)
                    assert rejected.returncode==2 and expected in rejected.stderr
                assert not (root/'rejected.replay').exists()
                joint_command=[*args.adapter,'--script',str(player_source),'--steps','1',*command[len(args.adapter)+1:]]
                process=subprocess.Popen(joint_command,stdout=log,stderr=subprocess.STDOUT)
                wait(lambda s:s.get('kind')=='new-game-setup' and s.get('controls',{}).get('start'))
                window=driver.window_for(process.pid); assert window is not None; place_window()
                if args.ordinary_player:
                    ordinary_content=root/'ordinary-content'; ordinary_content.mkdir()
                    for original in args.content.iterdir():
                        if original.is_file() and original.suffix.lower()=='.txt': shutil.copy2(original,ordinary_content/original.name)
                    load(source,ordinary_content); ordinary=playable()
                    assert ordinary['automation']['Status']=='Ready' and 'Game and scripts can be saved' in ordinary['automation']['Detail']
                    assert ordinary['scenarioAutomation'] is None
                    ordinary_ready=root/'ordinary-ready.oc2save'; ordinary_ready.write_bytes(save('Single-Loaded.oc2save'))
                    assert ordinary_ready.read_bytes().startswith(b'OC2DSP01')
                    click('new-game'); load(ordinary_ready); question('resume-player-scripts'); click('accept')
                    ready=playable(); assert ready['automation']['Status']=='Ready' and ready['commandState']['script.start']['enabled']
                    click('script.start')
                    ordinary_pending=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt')=='Saved player branch'
                        and s['commandState']['save']['enabled'] and (s.get('choices',{}).get('0') or {}).get('enabled'))
                    click('script.pause'); wait(lambda s:(s.get('automation') or {}).get('Paused'))
                    ordinary_id=ordinary_pending['command']['Interaction']['Id']
                    ordinary_path=root/'ordinary-player.oc2save'; ordinary_image=save('Single-Loaded.oc2save'); ordinary_path.write_bytes(ordinary_image)
                    damaged=bytearray(ordinary_image); damaged[-1]^=1
                    corrupt=root/'ordinary-corrupt.oc2save'; corrupt.write_bytes(damaged)
                    click('new-game'); load(corrupt)
                    wait(lambda s:s.get('kind')=='new-game-setup' and 'Could not start' in s.get('message','')); click('return')
                    wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==ordinary_id)
                    click('new-game'); load(ordinary_path); question('resume-player-scripts'); click('cancel-setup')
                    wait(lambda s:s.get('kind')=='new-game-setup' and not s.get('busy')); click('return')
                    retained=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==ordinary_id)
                    assert retained['automation']['Paused'] and semantic(retained)==semantic(ordinary_pending)
                    checks.append({'name':'ordinary-player-ready-pending-and-failed-load-preservation','state':retained})
                    ordinary_content.rename(root/'ordinary-content-removed'); player_source.rename(root/'ordinary-source-removed.lua')
                    driver.close_window(window); assert process.wait(timeout=10)==0; observation.unlink()
                    ordinary_start=[*command,'--game','loaded','--load-save',str(ordinary_path)]
                    process=subprocess.Popen(ordinary_start,stdout=log,stderr=subprocess.STDOUT)
                    question('resume-player-scripts'); window=driver.window_for(process.pid); assert window is not None
                    place_window(); click('accept')
                    cold=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==ordinary_id
                        and (s.get('choices',{}).get('0') or {}).get('enabled'))
                    assert cold['automation']['Paused'] and semantic(cold)==semantic(ordinary_pending)
                    assert cold['cursor']==ordinary_pending['cursor'] and cold['scenarioAutomation'] is None
                    subprocess.run(['import','-window',str(window),str(args.output)+'.ordinary-choice.png'],check=True,timeout=10)
                    driver.click(window,cold['choices']['0'])
                    wait(lambda s:not (s.get('command') or {}).get('Interaction') and s['commandState']['save']['enabled'])
                    accepted=root/'ordinary-accepted.oc2save'; accepted.write_bytes(save('Single-Loaded.oc2save'))
                    click('new-game'); load(accepted,root/'nonexistent-content'); question('resume-player-scripts'); click('accept')
                    wait(lambda s:s.get('ready') and (s.get('automation') or {}).get('Paused') and not (s.get('command') or {}).get('Interaction'))
                    click('script.pause'); done=wait(lambda s:(s.get('automation') or {}).get('Status')=='Completed')
                    assert semantic(done)==semantic(ordinary_pending)
                    completed=root/'ordinary-completed.oc2save'; completed.write_bytes(save('Single-Loaded.oc2save'))
                    click('new-game'); load(completed,root/'nonexistent-content'); question('resume-player-scripts'); click('accept')
                    done=wait(lambda s:s.get('ready') and (s.get('automation') or {}).get('Status')=='Completed')
                    checks.append({'name':'ordinary-cold-source-free-accepted-and-completed-restore','state':done,'command':ordinary_start})
                    click('script.start')
                    wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt')=='Saved player branch')
                    click('script.cancel')
                    wait(lambda s:(s.get('automation') or {}).get('Status')=='Cancelled' and s['commandState']['save']['enabled'])
                    cancelled=root/'ordinary-cancelled.oc2save'; cancelled.write_bytes(save('Single-Loaded.oc2save'))
                    click('new-game'); load(cancelled,root/'nonexistent-content'); question('resume-player-scripts'); click('accept')
                    cancelled_state=wait(lambda s:s.get('ready') and (s.get('automation') or {}).get('Status')=='Cancelled')
                    assert cancelled_state['commandState']['script.start']['enabled']
                    checks.append({'name':'ordinary-cancelled-task-restore-and-explicit-restart','state':cancelled_state})
                else:
                    load(package,scenario_setup=True); script_selection(); finish_script_setup(False)
                    recovery=playable()
                    assert recovery['automation']['Status']=='Ready' and recovery['scenarioAutomation']['Status']=='Disabled'
                    assert recovery['commandState']['script.start']['enabled'] and not recovery['commandState']['scenario-script.pause']['enabled']
                    assert scenario_checkpoint(save('Single-Scenario.oc2save')).startswith(b'OC2DSK02')
                    checks.append({'name':'joint-player-ready-with-scenario-recovery','state':recovery})
                    click('new-game')
                    load(package,scenario_setup=True); script_selection(); finish_script_setup(True)
                    joint_ready=wait(lambda s:(s.get('automation') or {}).get('Status')=='Ready'
                        and ((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt')=='Saved package branch'
                        and s['commandState']['save']['enabled'] and (s.get('choices',{}).get('0') or {}).get('enabled'))
                    click('scenario-script.pause'); wait(lambda s:(s.get('scenarioAutomation') or {}).get('Paused'))
                    ready_image=save('Single-Scenario.oc2save'); assert scenario_checkpoint(ready_image).startswith(b'OC2DSK02')
                    ready_path=root/'joint-ready.oc2save'; ready_path.write_bytes(ready_image)
                    ready_gold=joint_ready['play']['Gold']
                    checks.append({'name':'joint-ready-explicit-start-independent-controls','state':read(),'command':joint_command})
                    parent.rename(root/'joint-parent-removed'); leaf.rename(root/'joint-leaf-removed'); player_source.unlink()
                    def open_joint_ready():
                        click('new-game'); load(ready_path); question('resume-player-scenario-scripts'); click('accept')
                        joint_ready=wait(lambda s:(s.get('automation') or {}).get('Status')=='Ready'
                            and (s.get('scenarioAutomation') or {}).get('Paused') and (s.get('choices',{}).get('0') or {}).get('enabled'))
                        assert joint_ready['play']['Gold']==ready_gold
                        driver.click(window,joint_ready['choices']['0'])
                        wait(lambda s:not (s.get('command') or {}).get('Interaction') and s['commandState']['script.start']['enabled'])

                    open_joint_ready()
                    if args.review_width:
                        action = 'scenario-script.cancel'
                        menu = driver.play_command(window, wait, action, open_only=True)
                        assert menu['menu'][action][-1]['bounds']['enabled']
                        time.sleep(.35)
                        path = Path(str(args.output) + '.scenario-cancel.png')
                        popup = driver.window_for(process.pid, excluding=window, visible=True)
                        assert popup
                        subprocess.run(['import', '-window', str(popup), str(path)], check=True, timeout=10)
                        driver.play_command(window, wait, action)
                        stopped = wait(lambda s: (s.get('scenarioAutomation') or {}).get('Status') == 'Cancelled')
                        assert stopped['automation']['Status'] == 'Ready' and stopped['play']['Gold'] == ready_gold
                        assert not stopped['commandState'][action]['enabled'] and not stopped['commandState']['scenario-script.pause']['enabled']
                        assert stopped['commandState']['script.start']['enabled']
                        driver.play_command(window, wait, 'script.start')
                        started = wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Spec', {}).get('Prompt') == 'Saved player branch')
                        assert started['scenarioAutomation']['Status'] == 'Cancelled' and started['play']['Gold'] == ready_gold
                        checks.append({'name': 'joint-cancel-scenario-start-player', 'capture': identity.sha(path),
                                       'path': menu['menu'][action], 'state': stopped, 'player': started['automation']})
                        open_joint_ready()
                    click('script.start')
                    pending=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt')=='Saved player branch'
                        and (s.get('choices',{}).get('0') or {}).get('enabled') and s['commandState']['save']['enabled'])
                    click('script.pause'); wait(lambda s:(s.get('automation') or {}).get('Paused'))
                    player_image=save('Single-Loaded.oc2save'); player_path=root/'joint-player.oc2save'; player_path.write_bytes(player_image)
                    pending_id=pending['command']['Interaction']['Id']
                    assert pending['play']['Gold']==ready_gold and pending['scenarioAutomation']['Paused']
                    assert not list((root/'storage').glob('.oc2-*.tmp'))
                    checks.append({'name':'joint-paused-player-dialog-save','state':read()})
                    subprocess.run(['import','-window',str(window),str(args.output)+'.player-choice.png'],check=True,timeout=10)
                    damaged=bytearray(player_image); damaged[-1]^=1; corrupt=root/'joint-corrupt.oc2save'; corrupt.write_bytes(damaged)
                    click('new-game'); load(corrupt)
                    wait(lambda s:s.get('kind')=='new-game-setup' and 'Could not start' in s.get('message',''))
                    click('return')
                    same=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==pending_id)
                    assert same['play']['Gold']==ready_gold
                    click('new-game'); load(player_path); question('resume-player-scenario-scripts'); click('cancel-setup')
                    wait(lambda s:s.get('kind')=='new-game-setup' and not s.get('busy')); click('return')
                    same=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==pending_id)
                    assert same['automation']['Paused'] and same['scenarioAutomation']['Paused']
                    checks.append({'name':'joint-rejected-load-preserves-dialog-and-tasks','state':same})
                    driver.close_window(window); assert process.wait(timeout=10)==0; observation.unlink()
                    # Cold resume supplies no player source; the image is the sole script source.
                    startup=[*command,'--game','loaded','--classic-content',str(args.content.resolve()),'--load-save',str(player_path)]
                    process=subprocess.Popen(startup,stdout=log,stderr=subprocess.STDOUT)
                    question('resume-player-scenario-scripts'); window=driver.window_for(process.pid); assert window is not None
                    place_window(); click('accept')
                    resumed=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Id')==pending_id
                        and (s.get('choices',{}).get('0') or {}).get('enabled'))
                    assert resumed['automation']['Paused'] and resumed['scenarioAutomation']['Paused']
                    assert resumed['play']['Gold']==ready_gold and resumed['cursor']==pending['cursor']
                    checks.append({'name':'joint-cold-restore-archived-source-and-prompt','state':resumed,'command':startup})
                    driver.click(window,resumed['choices']['0'])
                    wait(lambda s:not (s.get('command') or {}).get('Interaction') and s['commandState']['save']['enabled'])
                    accepted_path=root/'joint-accepted.oc2save'; accepted_path.write_bytes(save('Single-Loaded.oc2save'))
                    click('new-game'); load(accepted_path); question('resume-player-scenario-scripts'); click('accept')
                    wait(lambda s:s.get('ready') and (s.get('automation') or {}).get('Paused') and s['commandState']['script.pause']['enabled'])
                    click('script.pause'); done=wait(lambda s:(s.get('automation') or {}).get('Status')=='Completed')
                    assert done['scenarioAutomation']['Paused'] and done['play']['Gold']==ready_gold
                    click('scenario-script.pause'); done=wait(lambda s:(s.get('scenarioAutomation') or {}).get('Status')=='Completed')
                    assert done['play']['Gold']==ready_gold+13 and done['automation']['Status']=='Completed'
                    assert 'HIDDEN' not in json.dumps(done) and 'PRIVATE BACKGROUND' not in json.dumps(done)
                    complete_path=root/'joint-done.oc2save'; complete_path.write_bytes(save('Single-Loaded.oc2save'))
                    click('new-game'); load(complete_path); question('resume-player-scenario-scripts'); click('accept')
                    done=wait(lambda s:s.get('ready') and (s.get('automation') or {}).get('Status')=='Completed')
                    assert done['scenarioAutomation']['Status']=='Completed' and done['play']['Gold']==ready_gold+13
                    checks.append({'name':'joint-accepted-branch-and-terminal-restore-once','state':done})
                    click('script.start')
                    prompt=wait(lambda s:((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('Prompt')=='Saved player branch')
                    assert prompt['command']['Interaction']['Id']!=pending_id
                    click('script.cancel')
                    cancelled=wait(lambda s:(s.get('automation') or {}).get('Status')=='Cancelled' and not (s.get('command') or {}).get('Interaction')
                        and s['commandState']['save']['enabled'])
                    cancel_path=root/'joint-cancelled.oc2save'; cancel_path.write_bytes(save('Single-Loaded.oc2save'))
                    click('new-game'); load(cancel_path); question('resume-player-scenario-scripts'); click('accept')
                    cancelled=wait(lambda s:s.get('ready') and (s.get('automation') or {}).get('Status')=='Cancelled')
                    assert cancelled['scenarioAutomation']['Status']=='Completed' and cancelled['play']['Gold']==ready_gold+13
                    checks.append({'name':'joint-explicit-restart-cancel-and-restore','state':cancelled})
                    driver.close_window(window); assert process.wait(timeout=10)==0; observation.unlink()
                    recording_command=[*args.adapter,'--human','--record',str(root/'guard.replay'),*command[len(args.adapter)+1:],
                        '--game','loaded','--classic-content',str(args.content.resolve()),'--load-save',str(ready_path)]
                    process=subprocess.Popen(recording_command,stdout=log,stderr=subprocess.STDOUT)
                    rejected=wait(lambda s:s.get('kind')=='new-game-setup' and 'Player step recording is not supported yet' in s.get('message',''))
                    checks.append({'name':'joint-ready-recording-load-rejected','state':rejected,'command':recording_command})
                    window=driver.window_for(process.pid); assert window is not None; place_window()
                    # Rejection leaves setup usable and does not poison a later ordinary recording.
                    load(source); playable()

            build = json.loads(Path(str(observation) + '.identity.json').read_text()); compiled = validate(build, desktop_automation=args.scenario_scripts)
            driver.close_window(window); assert process.wait(timeout=10) == 0
            checks.append({'name': 'native-close', 'exitCode': 0})
            if args.record_replay: replay_recording(replay_path)
            if any(identity.sha(Path(path)) != digest for path, digest in {**artifacts, **content, **inputs}.items()) or any(
                    identity.sha(identity.ROOT / path) != digest for path, digest in reporting.items()):
                raise RuntimeError('Inputs changed during native run')
            args.output.write_text(json.dumps({'format': 'openciv2-native-scenario-desktop/1', 'checks': checks, 'identity': build,
                'compiledSources': compiled, 'contentInputs': content, 'saveInputs': inputs, 'authoredFixture': authored, 'scriptedFixture':scripted_fixture,
                'fixtureCommand': fixture_command, 'command': initial_command, 'reportingSources': reporting, 'invokedArtifacts': artifacts}, indent=2) + '\n')
            print(f'{len(checks)} native scenario desktop checks passed.')
        except BaseException:
            Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
            Path(str(args.output) + '.partial.json').write_text(json.dumps(checks, indent=2))
            from PIL import ImageGrab
            try: ImageGrab.grab(xdisplay=__import__('os').environ['DISPLAY']).save(str(args.output) + '.failure.png')
            except OSError: pass
            raise
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
