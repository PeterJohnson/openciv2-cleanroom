# Classic built-in gameplay defaults

These six complete first-wave components transcribe the repository's classic
MGE 5.4.0f, patch 3 specifications. Start at [gameplay.json](gameplay.json).
They contain no original text-file payloads and require no original installation.
They are not the text-backed `rules.json` tables or a complete playable pack.

The [format and consumer bindings](../../../docs/content/gameplay-format.md)
define each field, normalization and customization limits. The
[provenance ledger](../../../docs/content/gameplay-defaults.json) pins the source
sections, files and semantic fingerprint. Repository licensing applies to this
owned transcription; no original-game execution is claimed.

From the repository root:

```sh
python tools/check_gameplay.py
```

Changing these operands requires a separately identified bundle in explicit
custom mode and updated descriptor hashes. Original peers cannot acquire custom
built-in rules from classic TXT or save files. Runtime loading and the documented first-wave consumers are implemented; see
[the implementation plan](../../../docs/implementation-plan.md) for remaining scope.


## Stock rules and city names

`rules.json`, `classic-compatibility.json`, `city-names.json` and
`city-preferences.json` are separate stock data components. They were adopted
byte-for-byte from the user-approved redistributable source branch
`codex/classic-menus-civilopedia`, revision
`03b586456fd42f3c55a4533deff65f190eb30753`. The user's approval covers these rules
and city-name catalogs; it explicitly excludes that branch's Civilopedia content.
No Civilopedia or other presentation payload was imported with this adoption.

The unchanged [original conversion receipt](classic-data-provenance.json) records
the source file hashes, converter revision, readable-ID normalization and four
component hashes. These are converted classic data, not independently authored
replacement values. The receipt's original copyright/provenance notice remains
applicable; conversion does not relicense the data under MIT. Its historical
validation statements retain their recorded scope. Current integration evidence
is recorded separately in the [desktop work record](../../../docs/m5-desktop.md#approved-stock-rules-and-city-names).

`ClassicRulesContent.Builtin` checks embedded hashes and admits all four files
through the current native readers. It supplies immutable input rules, names,
preferences and source bytes for native package composition. The twelve rule
tables preserve all classic identities, including disabled slots. Installed
movement is derived from raw movement points once per owner. Names include every
starting tribe and 24 fallback names. No CITYPREF source was supplied: the native
preference component preserves the documented empty-list/unchanged-defense policy.
The unrepresentable terminal `@end` selector remains omitted as recorded in the
receipt. The retained `BARBARIANS` name list is not the separate native ransom-text
provider.

These components are not a complete playable content pack. Production text,
menus, encyclopedia content and other presentation documents require their own
approved sources or authored replacements. Generated-game, founding, save/restore
and replay checks use an explicitly authored test presentation pack; no installed
classic rules or city files are consulted.

```sh
python3 -m unittest discover -s tests -p test_classic_gameplay_data.py -v
python3 tests/rules_cli.py src/OpenCiv2.Cli/bin/Release/net11.0/oc2
```

The first command requires the pinned `tools/requirements-schemas.txt` dependencies.
