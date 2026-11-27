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


if __name__ == '__main__': unittest.main()
