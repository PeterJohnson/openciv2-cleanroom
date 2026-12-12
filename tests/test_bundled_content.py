"""Shipped pack structure/provenance checks, separate from runtime/UI admission."""
import json
from pathlib import Path
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
from check_content_schemas import SchemaSet, read_json
from stage_bundled_content import stage, STOCK_NAMES


class BundledContentTests(unittest.TestCase):
    def test_complete_staged_pack_and_component_provenance(self):
        schemas = SchemaSet(ROOT / "docs/content/schemas")
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory)
            stage(output)
            manifest = read_json(output / "content.json")
            self.assertEqual([], schemas.errors(manifest))
            for filename in STOCK_NAMES:
                self.assertEqual((output / filename).read_bytes(),
                                 (ROOT / "data/gameplay/classic-mge-5.4.0f" / filename).read_bytes())
            for path in output.glob("*.json"):
                if path.name.endswith("provenance.json"):
                    continue
                with self.subTest(path=path.name):
                    self.assertEqual([], schemas.errors(read_json(path)))
            text = read_json(output / "text.en.json")
            provenance = read_json(output / "text-provenance.json")
            self.assertEqual({m["id"] for m in text["messages"]}, set(provenance["messages"]))
            self.assertEqual({m["id"] for m in text["helpTopics"]}, set(provenance["helpTopics"]))
            self.assertEqual(set(read_json(output / "rules.json")["globalRules"]),
                             {m["subject"]["globalRule"] for m in text["helpTopics"]
                              if "globalRule" in m["subject"]})
            interactions = {m["subject"]["interaction"] for m in text["helpTopics"]
                            if "interaction" in m["subject"]}
            self.assertEqual(22, len(interactions))
            self.assertTrue({"events.events", "events.turn", "events.text"} <= interactions)
            self.assertIn("original copyright/license", (output / "README.md").read_text())

    def test_direction_and_terrain_menu_semantics(self):
        # U01 direction indices and U03 jobs, not positional enumeration of English labels.
        text = read_json(ROOT / "data/content/classic-en/text.en.json")
        labels = {r["id"]: r["text"] for r in text["labels"]}
        self.assertEqual("Northeast", labels["menu.action.move.0"])
        self.assertEqual("North", labels["menu.action.move.7"])
        self.assertEqual("Build fortress", labels["menu.action.work.4"])
        self.assertEqual("Build road or railroad", labels["menu.action.work.5"])
        self.assertEqual("Build airbase", labels["menu.action.work.10"])


if __name__ == "__main__":
    unittest.main()
