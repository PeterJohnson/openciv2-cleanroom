"""Stock data receipts/shapes and source-transcribed samples; no game execution.

Contracts: content/data-format sections 4/5 and appendices A/B; F03 sections 3–8.
Source hashes and the one CITY selection limitation live with the shipped data.
"""

import hashlib
import json
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
from check_content_schemas import SchemaSet, read_json

DATA = ROOT / "data/gameplay/classic-mge-5.4.0f"


class ClassicGameplayDataTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.rules = read_json(DATA / "rules.json")
        cls.mapping = read_json(DATA / "classic-compatibility.json")
        cls.names = read_json(DATA / "city-names.json")

    def test_receipts_and_complete_document_schemas(self):
        schemas = SchemaSet(ROOT / "docs/content/schemas")
        ledger = read_json(DATA / "classic-data-provenance.json")
        self.assertEqual(set(ledger["files"]),
                         {"rules", "compatibility", "cityNames", "cityPreferences"})
        for entry in ledger["files"].values():
            with self.subTest(path=entry["path"]):
                path = DATA / entry["path"]
                self.assertEqual(path.parent, DATA)
                self.assertEqual(hashlib.sha256(path.read_bytes()).hexdigest(), entry["sha256"])
                document = read_json(path)
                self.assertEqual(document["format"], entry["format"])
                self.assertEqual(schemas.errors(document), [])
        baseline = read_json(ROOT / "docs/content/gameplay-defaults.json")
        self.assertEqual(ledger["converter"]["validationGameplaySemanticSha256"],
                         baseline["baseline"]["semanticSha256"])

    def test_complete_classic_identities_and_references(self):
        counts = {"advances": 100, "improvements": 67, "units": 62, "terrain": 33,
                  "governments": 7, "tribes": 21, "commodities": 16, "orders": 12,
                  "difficulties": 6, "diplomaticAttitudes": 9}
        for collection, count in counts.items():
            with self.subTest(collection=collection):
                ids = {row["id"] for row in self.rules[collection]}
                slots = self.mapping["ruleSlots"][collection]
                self.assertEqual(len(ids), count)
                self.assertEqual({row["id"] for row in slots}, ids)
                first = 1 if collection == "orders" else 0
                self.assertEqual({row["slot"] for row in slots}, set(range(first, first + count)))
        advance_ids = {row["id"] for row in self.rules["advances"]}

        def check_reference(ref):
            if "advance" in ref:
                self.assertIn(ref["advance"], advance_ids)
            else:
                self.assertIn(ref["special"], ("none", "never"))

        for row in self.rules["advances"]:
            for ref in row["prerequisites"]:
                check_reference(ref)
        for collection in ("improvements", "units"):
            for row in self.rules[collection]:
                check_reference(row["prerequisite"])
                if collection == "units":
                    check_reference(row["obsoleteBy"])
        wonders = self.rules["wonderObsolescence"]
        self.assertEqual({r["wonder"] for r in wonders},
                         {r["id"] for r in self.mapping["ruleSlots"]["improvements"] if r["slot"] >= 39})
        for row in wonders:
            check_reference(row["advance"])

    def test_readable_ids_preserve_imported_values_and_slots(self):
        # The retained raw converter hashes are an independent pre-rename baseline.
        # Resolve through the compatibility slots, never through display names or
        # the current order of either JSON collection, then restore converter IDs.
        source_ids = {}
        for collection, entries in self.mapping["ruleSlots"].items():
            for entry in entries:
                identity = entry["id"]
                self.assertRegex(identity, r"^[a-z][a-z-]*\.[a-z][a-z0-9-]*$")
                self.assertNotIn(identity, source_ids)
                row = entry["slot"] - (collection == "orders")
                source_ids[identity] = f"classic.{collection.lower()}.{row}"
        self.assertEqual(len(source_ids), 333)
        for identity, slot in (("advance.alphabet", 1), ("unit.settlers", 0),
                               ("advance.monarchy", 54), ("advance.communism", 15),
                               ("advance.fundamentalism", 31), ("advance.republic", 71),
                               ("advance.democracy", 21)):
            collection = "units" if identity.startswith("unit.") else "advances"
            self.assertIn({"id": identity, "slot": slot}, self.mapping["ruleSlots"][collection])
        self.assertIn({"id": "terrain.grassland-resource-one", "slot": 13},
                      self.mapping["ruleSlots"]["terrain"])
        self.assertIn({"id": "terrain.grassland-resource-two", "slot": 24},
                      self.mapping["ruleSlots"]["terrain"])
        self.assertIn({"id": "order.unnamed", "slot": 12}, self.mapping["ruleSlots"]["orders"])

        def restore(value):
            if isinstance(value, str):
                return source_ids.get(value, value)
            if isinstance(value, list):
                return [restore(item) for item in value]
            if isinstance(value, dict):
                return {key: restore(item) for key, item in value.items()}
            return value

        ledger = read_json(DATA / "classic-data-provenance.json")
        for role, document in (("rules", self.rules), ("compatibility", self.mapping)):
            self.assertNotRegex(json.dumps(document), r'"classic\.[a-z]+\.\d+"')
            canonical = json.dumps(restore(document), ensure_ascii=False,
                                   sort_keys=True, separators=(",", ":")) + "\n"
            self.assertEqual(hashlib.sha256(canonical.encode("utf-8")).hexdigest(),
                             ledger["converter"]["rawOutputSha256"][role])

    def test_source_samples_preserve_units_references_and_disabled_slots(self):
        # Independently transcribed RULES rows, not values generated by the loader.
        rules = self.rules
        self.assertEqual(rules["globalRules"]["roadMovementMultiplier"], 3)
        self.assertEqual(rules["globalRules"]["shieldBoxRows"], 10)
        self.assertEqual(rules["globalRules"]["fundamentalismFreeSupport"], 8)
        self.assertEqual(rules["globalRules"]["communismPalaceDistance"], 1)
        self.assertEqual(rules["orders"][-1]["name"], "")
        self.assertEqual(rules["orders"][-1]["shortcutHint"], "")
        units = {row["name"]: row for row in rules["units"]}
        self.assertEqual([units["Settlers"][k] for k in
                          ("movementPoints", "attack", "defense", "hitPoints", "costRows")],
                         [1, 0, 1, 20, 4])
        self.assertEqual(units["Trireme"]["capacity"], 2)
        self.assertEqual(units["Trireme"]["abilities"], ["coast-bound"])
        self.assertEqual(set(units["AEGIS Cruiser"]["abilities"]),
                         {"see-two", "anti-air-defense", "detect-submarines"})
        self.assertEqual(units["Nuclear Msl."]["attack"], 99)
        self.assertEqual(units["Nuclear Msl."]["abilities"], ["destroyed-after-attack"])
        self.assertEqual(sum(r["prerequisite"] == {"special": "never"} for r in rules["units"]), 11)
        advances = {row["name"]: row for row in rules["advances"]}
        self.assertEqual(advances["Alphabet"]["prerequisites"], [{"special": "none"}] * 2)
        self.assertEqual(advances["Plumbing"]["prerequisites"], [{"special": "never"}] * 2)
        self.assertEqual(advances["Future Technology"]["prerequisites"],
                         [{"advance": "advance.fusion-power"}, {"advance": "advance.recycling"}])
        self.assertEqual(rules["wonderObsolescence"][1],
                         {"wonder": "wonder.hanging-gardens", "advance": {"advance": "advance.railroad"}})

    def test_stock_city_lists_and_missing_preference_policy(self):
        names = {r["pluralName"].lower(): r["cityNames"] for r in self.names["civilizations"]}
        for tribe in self.rules["tribes"]:
            self.assertTrue(names[tribe["pluralName"].lower()])
        self.assertEqual(names["romans"][:3], ["Rome", "Veii", "Antium"])
        self.assertEqual(len(names["romans"]), 44)
        self.assertEqual(len(self.names["fallbackNames"]), 24)
        self.assertEqual(names["extra"], self.names["fallbackNames"])
        self.assertNotIn("end", names)  # Explicitly recorded unsupported terminal selector.
        self.assertEqual(read_json(DATA / "city-preferences.json"),
                         {"format": "openciv2-city-preferences/1",
                          "humanCityDefensePriority": "unchanged", "buildPreferences": []})


if __name__ == "__main__":
    unittest.main()
