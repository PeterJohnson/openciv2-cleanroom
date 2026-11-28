"""M4a schema/provenance checks; expectations come from the declared content contract."""
import copy
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools'))
from check_content_schemas import SchemaSet, read_json
from check_rule_behaviors import check


class RuleBehaviorDataTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.schemas = SchemaSet(ROOT / 'docs/content/schemas')
        cls.document = read_json(ROOT / 'data/gameplay/classic-mge-5.4.0f/behaviors.json')

    def test_provenance(self):
        self.assertEqual((55, 210), check())

    def test_strict_expressions_and_integer_operands(self):
        for expression in ({'execute': 'file.lua'}, {'all': []}, {'not': True, 'all': [True]}):
            document = copy.deepcopy(self.document)
            document['requirements']['terrain.worker.role'] = expression
            self.assertTrue(self.schemas.errors(document))
        document = copy.deepcopy(self.document)
        document['modifiers']['building.temple.oracle-factor']['then'] = 1.5
        self.assertTrue(self.schemas.errors(document))

    def test_versioned_manifest_has_no_implicit_fields(self):
        document = read_json(ROOT / 'data/gameplay/classic-mge-5.4.0f/gameplay.json')
        document['format'] = 'openciv2-gameplay/2'
        self.assertTrue(self.schemas.errors(document))
        document['behaviors'] = {'path': 'behaviors.json', 'sha256': '0' * 64}
        document['hooks'] = []
        self.assertEqual([], self.schemas.errors(document))
        document['hooks'] = [{'source': 'unqualified.lua'}]
        self.assertTrue(self.schemas.errors(document))
        document['format'] = 'openciv2-gameplay/1'
        self.assertTrue(self.schemas.errors(document))

    def test_scenario_declarations_and_typed_facts(self):
        document = copy.deepcopy(self.document)
        document.update(format='openciv2-rule-behaviors/2', scenario={
            'version': 3, 'variables': [{'id': 'campaign.open', 'initial': False}]})
        document['requirements']['terrain.fortress.technology'] = {
            'all': [{'scenarioEquals': {'id': 'campaign.open', 'value': True}},
                    {'not': {'scenarioAtLeast': {'id': 'campaign.phase', 'value': 2}}}]}
        self.assertEqual([], self.schemas.errors(document))  # References bind in the runtime.
        for invalid in [None, {}, [], 1.5, 2147483648, 'x' * 257]:
            changed = copy.deepcopy(document)
            changed['scenario']['variables'][0]['initial'] = invalid
            self.assertTrue(self.schemas.errors(changed), repr(invalid))
        for invalid in ['Uppercase', 'with space', 'a' * 129, 'name\n']:
            changed = copy.deepcopy(document)
            changed['scenario']['variables'][0]['id'] = invalid
            self.assertTrue(self.schemas.errors(changed), repr(invalid))
        changed = copy.deepcopy(document)
        changed['format'] = 'openciv2-rule-behaviors/1'
        self.assertTrue(self.schemas.errors(changed))
        changed = copy.deepcopy(document)
        changed['requirements']['terrain.fortress.technology'] = {'scenarioAtLeast': {'id': 'campaign.open', 'value': True}}
        self.assertTrue(self.schemas.errors(changed))

    def test_explicit_hook_descriptor(self):
        document = read_json(ROOT / 'data/gameplay/classic-mge-5.4.0f/gameplay.json')
        document.update(format='openciv2-gameplay/2', mode='custom',
                        behaviors={'path': 'behaviors.json', 'sha256': '0' * 64})
        hook = {'id': 'fortress-gate', 'site': 'terrain.fortress.technology',
                'api': 'openciv2-rule-hooks/1', 'profile': 'openciv2-numeric-lua-pilot/2',
                'path': 'rules.lua', 'sha256': '0' * 64, 'export': 'fortress', 'binding': 'replace',
                'inputs': [{'name': 'known', 'fact': {'knowsAdvance': 'advance.radio'}}],
                'output': {'kind': 'boolean', 'minimum': 0, 'maximum': 1}}
        document['hooks'] = [hook]
        self.assertEqual([], self.schemas.errors(document))
        for key, value in [('binding', 'append'), ('profile', 'unknown'), ('export', 'bad-name'),
                           ('output', {'kind': 'integer', 'minimum': 0, 'maximum': 2}),
                           ('inputs', [{'name': 'x', 'fact': {'all': [True]}}])]:
            invalid = copy.deepcopy(document); invalid['hooks'][0][key] = value
            self.assertTrue(self.schemas.errors(invalid), key)


if __name__ == '__main__': unittest.main()
