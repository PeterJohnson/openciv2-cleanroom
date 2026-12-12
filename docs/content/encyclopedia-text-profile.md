# Native Civilopedia text profile

`NativeEncyclopediaTextSource.Load` admits the selected locale's P08 labels and
facts from `openciv2-text/1`. `NativeEncyclopediaPages.Create` performs that admission
when the desktop owner explicitly prepares a book. The selected encyclopedia
catalog supplies topic identities, literal descriptions, links and scenario policies.
This profile implements [native text §6](data-format.md#6-text-and-interaction-catalogs)
and [P08](../algorithms/P08-civilopedia-and-technology-tree.md); it is a project
registry, not a claim that the original game used semantic text IDs.

The complete profile has 28 labels and 101 facts. Missing required content fails
with `missing-encyclopedia-text`; malformed IDs, mappings, types or runs fail with
`invalid-content`. Empty labels and empty fact bodies are intentional content.
Unrelated message/help/advice semantics are not admitted by this consumer, although
text collection identities and selected-locale compatibility targets are checked.
`content validate-encyclopedia` still validates the topic catalog only.

## Captions

Label IDs have the prefix `encyclopedia.` followed by these suffixes. The numeric
column documents the Appendix A classic import address, `LABELS/LABELS/index`;
native authors use the semantic ID.

| Classic index | Semantic suffix |
| --- | --- |
| 14 | none |
| 64 | food |
| 69 | trade |
| 121 | prerequisites |
| 122 | allows |
| 123 | also-requires |
| 127 | attack |
| 128 | defense |
| 129 | movement |
| 130 | hit-points |
| 131 | firepower |
| 132 | cost |
| 158 | maintenance |
| 159 | expires |
| 659 | move-cost |
| 660 | defense-bonus |
| 661 | terrain-type |
| 662 | shields |
| 663 | irrigation-effect |
| 664 | irrigation-time |
| 665 | mining-effect |
| 666 | mining-time |
| 667 | not-applicable |
| 668 | transformation |
| 669 | roads |
| 670 | resources |
| 706 | normal |
| 707 | road-movement |

## Authored facts

These facts have no parameters, except the resource comparisons below.

- Each improvement or wonder at rule slots 1–66 uses
  `improvement.effect.<rule-id>`. Its import address is `PEDIA/PEDIAIMPROVE<n>`
  with an absent index; slot 0 has no fact.
- The fifteen unit capability facts use `unit.<ability-name>` in the native rules'
  ability order, except `alpine`, whose fact ID is `unit.alpine-movement`.
  Their addresses are `PEDIA/PEDIAUNITFACTS/0..14`. Selection follows the named
  abilities, with ordered fragments. Retained classic bit 15 selects no fact.
- `advance.government-access` is selected for advance slots 54, 15, 31, 71 and 21.
  Its address is `PEDIA/PEDIACIVFACTS/0`.
- `advance.effect.<rule-id>` is selected for slots 18, 66, 67, 70, 56, 24, 89, 59,
  32, 60 and 15, respectively mapping to `PEDIA/PEDIACIVFACTS/1..11`. Advance 15
  therefore receives government access followed by its own effect.
- `advance.wonder-expiration` supplies the expiration-row caption, at
  `PEDIA/PEDIACIVFACTS/12`. Wonder targets come from current rules.

Rule slots here define P08 gameplay meanings; JSON order and translated display
names do not assign slots. The rule IDs in effect keys are the selected semantic
identities. Native bodies are already decoded prose: carets, asterisks, percent
sequences, whitespace and Unicode remain literal. No classic marker stripping or
expiration-prefix transform is repeated.

## Resource comparisons

All comparison IDs start with `terrain.resource.`. These typed facts replace the
classic label templates; `LABELS/LABELS/<index>` is their import address.

| Index | Semantic suffix | Supplied parameters |
| --- | --- | --- |
| 708 | food-increase | `terrain: text`, `from: integer`, `to: integer` |
| 709 | food-unchanged | none |
| 710 | shields-increase | `from: integer`, `to: integer` |
| 711 | trade-increase | `from: integer`, `to: integer` |
| 712 | trade-unchanged-after-shields | none |
| 713 | shields-unchanged | none |
| 714 | trade-unchanged | none |

The query supplies the current base-terrain name and numeric yields. A fact may
declare any subset of its signature, and its runs may reorder or repeat declared
parameters. Unknown names, wrong types and undeclared references reject. Runs
concatenate once with no implicit separators; integers use invariant decimal
format. Inserted text is never parsed as a template. For example:

```json
{
  "id": "terrain.resource.food-increase",
  "parameters": {"terrain": "text", "from": "integer", "to": "integer"},
  "body": [
    {"parameter": "terrain"}, {"text": ": "},
    {"parameter": "from"}, {"text": " → "}, {"parameter": "to"}
  ]
}
```

## Selection, policy and restoration

The registry's default IDs work without text mappings. A selected compatibility
`textLookups` entry may associate a registry address with a custom native ID of
the same kind. Addresses use ASCII-insensitive section comparison, uppercase
resource stems and distinct absent/zero indices. Duplicate addresses, dangling
targets and wrong kinds reject. Runtime page requests remain semantic; the
resolved role table hides these import aliases from the page consumer. There is
no fallback to another locale or classic text.

`descriptionsAvailable` and `showStandardAdvanceFacts` retain P08's independent
operation gates. Outside Scenario mode, general descriptions remain available;
concept descriptions always remain available. The advance-fact gate applies even
outside Scenario mode. Disabling standard advance facts suppresses the twelve
selected fragments while retaining expiration rows when the first gate permits
them. Numeric facts and prerequisite relationships remain rule-derived.

Authored links retain order and repetitions. An authored topic for a disabled rule
keeps that rule's current name but cannot become a navigation target. Missing
classic rule IDs in the desktop hybrid profile are bound through the selected
native rules' validated slot mappings into a temporary snapshot. Existing IDs,
names and operands remain unchanged; unknown existing IDs reject catalog binding.
No runtime rule mutation or name-based identity inference occurs.

Sources are retained in the existing native content archive, including selected
locale and compatibility bytes. Owner restoration needs no original directories.
A book holds immutable content and observer knowledge; a new book uses current
rules. Invalid preparation publishes no replacement and cannot mutate world/RNG.
The host must discard private books/history when the observer binding is revoked.
[Desktop browsing controls](../civilopedia.md) consume these prepared pages. The
[bundled profile](bundled-classic.md) supports standalone startup.
