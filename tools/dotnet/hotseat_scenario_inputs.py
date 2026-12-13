"""Authored hybrid native hotseat package; no original-game observation claim."""
import hashlib
import csv
from pathlib import Path
import io
import json
import shutil
import wave


def add_scenario_messages(text):
    # The selected package owns lifecycle choices as well as the briefing.
    # Keep authored overrides, using project English for other messages in
    # both test locales. The generated catalog is hashed with the fixture.
    catalog = Path(__file__).resolve().parents[2] / 'data/content/classic-en/text.en.json'
    bundled = json.loads(catalog.read_bytes())
    for key in ('labels', 'messages'):
        authored = {row['id'] for row in text[key]}
        text[key].extend(row for row in bundled[key] if row['id'] not in authored)


def add_scenario_cities(pack, source, classic_rules):
    # F03 section 7: this fixture accepts the selected stock text's 21 leader
    # rows, using only the sixth field (plural name), not executable behavior.
    lines = classic_rules.read_text(encoding='cp1252').splitlines()
    start = lines.index('@LEADERS') + 1
    leaders = list(csv.reader(lines[start:start + 21], skipinitialspace=True))
    assert len(leaders) == 21 and all(len(row) >= 7 for row in leaders)
    plurals = list(dict.fromkeys([row[5].strip() for row in leaders] + ['Scenario People ' + str(i) for i in range(8)]))
    pack['files']['cityNames'] = source('cityNames.json', {'format': 'openciv2-city-names/1',
        'civilizations': [{'pluralName': plural, 'cityNames': ['Native Home', 'Native Reach']} for plural in plurals],
        'fallbackNames': ['Native Fallback']})
    pack['files']['cityPreferences'] = source('cityPreferences.json', {'format': 'openciv2-city-preferences/1',
        'humanCityDefensePriority': 'unchanged', 'buildPreferences': []})


def create_package(root, scenario, rules, message, script=None, script_reads=None, turn_event=None, script_operations=None, *, classic_rules):
    root.mkdir()
    def source(name, value):
        data = value if isinstance(value, bytes) else json.dumps(value, ensure_ascii=False).encode()
        (root / name).write_bytes(data)
        return {'path': name, 'sha256': hashlib.sha256(data).hexdigest()}
    shutil.copytree(rules.parent, root / 'rules')
    pack = {'format': 'openciv2-content-pack/1', 'id': 'fixture.hotseat', 'revision': 1,
        'profile': 'classic-mge-5.4.0f', 'defaultLocale': 'en', 'base': None, 'compatibility': None,
        'provenance': {'authors': ['OpenCiv2 test authors'], 'license': 'MIT',
            'notes': ['Hybrid authored scenario; other gameplay services use installed Classic text.']},
        'files': {}, 'gameplay': {'path': 'rules/gameplay.json', 'sha256': hashlib.sha256(rules.read_bytes()).hexdigest()}}
    pack['files']['rules'] = source('rules.json', {'format': 'openciv2-rules/1'})
    add_scenario_cities(pack, source, classic_rules)
    events = [
        {'id': 'event.load', 'trigger': {'type': 'scenarioLoaded'}, 'once': True,
         'actions': {'showText': {'lines': [message]}, 'playSound': {'sound': 'sound.native'}}}]
    if turn_event is not None: events.append(turn_event)
    pack['files']['events'] = source('events.json', {'format': 'openciv2-events/1', 'events': events})
    for locale in ('en', 'fr'):
        text = {'format': 'openciv2-text/1', 'locale': locale, 'labels': [], 'helpTopics': [], 'facts': [],
            'productionAdvice': {}, 'messages': [{'id': 'briefing.authored',
            'parameters': {'name': 'text', 'technologyParadigm': 'integer', 'start': 'text', 'end': 'text'},
            'title': [{'text': locale + ' package briefing'}],
            'body': [{'text': 'Literal %STRING0 世界\n'}, {'parameter': 'name'}, {'text': '\nCost '},
                {'parameter': 'technologyParadigm'}, {'text': '/10\n'}, {'parameter': 'start'}, {'text': ' to '}, {'parameter': 'end'}],
            'choices': [{'id': 'continue', 'label': [{'text': 'Begin campaign'}]}], 'defaults': {'choice': 'continue'}}]}
        add_scenario_messages(text)
        documents = {'format': 'openciv2-documents/1', 'locale': locale, 'credits': [],
            'briefings': [{'id': 'briefing.hotseat', 'scenario': 'scenario.hotseat', 'message': 'briefing.authored'}]}
        for key, value in {'text': text, 'documents': documents,
            **{key: {'format': f'openciv2-{key}/1', 'locale': locale} for key in ('menus', 'encyclopedia', 'council')}}.items():
            pack['files'].setdefault(key, {})[locale] = source(key + '.' + locale + '.json', value)
    pack['scenarios'] = [{'id': 'scenario.hotseat', 'world': source('world.scn', scenario.read_bytes())}]
    if script is not None:
        pack['scenarios'][0]['scripts'] = source('tasks.json', {'format': 'openciv2-scenario-scripts/1', 'tasks': [{'id': 'task.main', 'source': source('main.lua', script.encode()),
            'api': 1, 'read': script_reads or ['civilizations'], 'operations': script_operations or ['scenario.change-money', 'scenario.dialog'],
            'recipients': [1, 2], 'execution': 'steps', 'stateVersion': 7}]})
    buffer = io.BytesIO()
    with wave.open(buffer, 'wb') as output:
        output.setnchannels(1); output.setsampwidth(2); output.setframerate(8000); output.writeframes(bytes(160))
    pack['resources'] = [{'id': 'sound.native', 'kind': 'audio', **source('native.wav', buffer.getvalue())}]
    source('content.json', pack)
    (root / 'EVENTS.TXT').write_text('Adjacent Classic events must not be imported.')
    (root / 'nearby.lua').write_text('error("Adjacent scripts must not run")')
    return root / 'content.json'
