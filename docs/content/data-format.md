# Standalone JSON content and classic text compatibility

Status: version 1 **format specification**, not yet a released format. Remaining
semantic integration and classic conversion work remain tracked in the
implementation plan. The [bundled English desktop profile](bundled-classic.md)
now supplies stock data and authored text for registered native consumers.
The [C# content loaders](../m1-content-runtime.md) implement the six built-in
gameplay components, common JSON admission and pack inheritance/selection with
hash-verified mounted inputs. The [native rule decoder](../m1-rule-content.md)
admits complete typed rule definitions and their references. The
[city-preference adapters](../m1-classic-text.md) validate native preference IDs
and apply both native and classic updates, with an explicit partial comparison
profile. City names and other text-backed component bodies still require
validation before session admission.
[JSON Schemas and developer validation](schemas/README.md) check document structure;
semantic pack validation remains open. The examples below are owned format
examples, not a stock data set or evidence of gameplay compatibility.

The game supports two content paths:

- **Standalone:** explicitly selected, versioned JSON content supplies rules,
  names and every required runtime text resource without an original installation
  or original text files. The [per-file inventory](text-resources.md) defines
  coverage and explicitly separates documentation and unconfirmed legacy files.
- **Classic compatibility:** user-selected classic text resources are read by
  compatibility adapters implementing F03, C01, P04, P08, P09 and S02. They remain
  supported inputs; installing them is optional for standalone play.

Both paths supply the same logical rule tables, naming services, semantic text
and event definitions. Mechanics, AI and map generation do not branch on the
source file format. Their owning [algorithm specifications](../algorithms/README.md)
remain authoritative. These formats describe content, not saved runtime state,
X02 fixtures, an executable script language or a new multiplayer protocol.

The [exact source archive](content-archive-format.md) preserves resolved pack
inputs for scenario persistence. World/event/task continuation and script
authorization remain separate session responsibilities.

## 1. Ownership and compatibility boundary

`oc2_formats` owns both JSON decoding and the classic text adapters. It consumes
explicit byte sources supplied by the I/O layer and publishes logical data or
an owner-defined operation into `oc2_game`/`oc2_session`. Presentation consumes
semantic text through view models. No text parser requires Avalonia or native widgets.
Image/font/audio decoding remains in `oc2_content` under [asset-format.md](asset-format.md).

Keep classic parsing and its effects at the compatibility boundary: section
lookup/fallback, encodings, name resolution, conversions, defaults, retained
values and accepted game/peer effects remain as specified. Under X01/F03,
unpublished parsing may be staged and failures handled without original partial
memory writes. Preserve in-game `keepNames`/leader-replacement policy; staging
does not permit discarding meaningful retained names or accepted changes. Parser
globals, stream position objects and allocation callbacks are not live game state.

Native JSON has a separate authoring contract: validate the complete selected
pack before a new-game installation, and report invalid data without partially
installing it. During a running session, apply validated content only through
the owner's permitted reload/editor operation and publication boundaries. No
implicit hot reload, city recalculation, event reset or leader-cursor reset.

Support existing classic scenario overrides, local-language variants and
section-specific fallback. A present custom file is not a request to fill every
missing row from native defaults. Preserve P04's explicit label-tail fallback,
F03's explicit advance/unit tails and the other owners' particular rules.
Do not replace them with a general JSON/text deep merge.

### Native authoring is semantic

Native files describe civilizations, rule parameters, units, advice, interactions,
scenarios and dialogue. They are not JSON transcriptions of classic file sections,
row positions, parser cursors or temporary flags. Use named identities and units
that express the game concept. For example city-name lists belong to a named
civilization, a unit has `hitPoints`, and a council response explicitly chooses
its continuation when included or skipped.

Classic addresses, slot mappings and otherwise unnamed retained values belong in
the optional [classic compatibility descriptor](#appendix-a-classic-compatibility-descriptor)
or the adapter's registered profile. Native algorithms consume semantic requests;
they must not open virtual RULES/GAME files or scan virtual section headers.
Some classic quirks affect results and therefore remain required **behavior**,
but their legacy encoding need not be the native authoring representation.

The observed-file [inventory](text-resources.md) deliberately names physical files:
it is compatibility evidence, not a template for native content. Raw file/wire
fixtures and import receipts likewise keep the encodings they document.

## 2. Common JSON conventions

Every document is one UTF-8 JSON object. `format` is the exact identifier listed
below. This unreleased version 1 draft and its examples evolve together; after
publication, an incompatible structural/semantic change requires a new version.
Reject duplicate keys, unknown required-format versions, unknown fields,
non-JSON numbers, invalid UTF-8 and unpaired surrogate escapes. Optional
`extensions` is an object keyed by dot-separated namespaced identifiers such as
`org.example.notes`. Keys have at least two segments, each matching
`[a-z][a-z0-9_-]*`. Version 1 extensions are metadata only and cannot alter
gameplay or required text semantics.

Numbers in gameplay input fields are mathematical integers in the signed
32-bit token domain used by F03/S02, unless a narrower semantic domain is stated.
This is an external authoring limit, not a runtime storage requirement. Parse integers
exactly, reject fractional values and never route them through an imprecise
floating representation. Apply the significant conversions specified below.
Strings, booleans, null and integers are not implicitly interchangeable.

IDs are nonempty ASCII strings matching `[a-z][a-z0-9_.-]*`. They identify content
within a namespace; they are not localized display names. Reject duplicate IDs
and unresolved references. Renaming display text must not renumber a unit,
technology, building, tribe or classic wire/file identity.

Rule records use semantic IDs. The selected gameplay profile and any explicit
compatibility descriptor resolve those IDs to the fixed identities used by the
classic algorithms and external saves/wire messages. Validate a complete unique
identity set; array position is never an implicit slot assignment. Custom IDs
need explicit mappings if the registered profile does not already know them.
Identity ordering still governs a consumer's specified scan or tie.

City-name lists, build preferences, text runs, choices, menu entries, document
blocks, concept declarations and event lists retain meaningful array order.
Named help/fact entries and council dialogue steps are addressed by ID, not
position. JSON object member order never determines gameplay, event action
order or a dialogue branch.

Native UI prose is Unicode and is not silently trimmed, case-folded or normalized.
Gameplay names that participate in classic matching, truncation or serialization
also follow the selected profile's declared comparison/serialization encoding.
Version 1 of the classic compatibility descriptor supports the explicit
`windows-1252` profile; additional encodings need a versioned adapter and tests.
This is a selected content profile, not a claim that every historical installation
uses that encoding. Preserve encoded-byte comparisons and owner-defined length
operations at classic boundaries, rather than replacing them with Unicode case
folding or character counts. Validate gameplay names against their actual classic
codec, including token delimiters and byte limits. Diagnose an unrepresentable
export; do not substitute question marks or add new truncation. Owner-required
truncation, such as C01 city-name publication, still applies.

The six [built-in gameplay components](gameplay-format.md) separately supply
selected values formerly fixed in the executable. They have shipped classic
defaults and explicit custom-mode admission; they do not duplicate these
text-backed records. Both native and classic text paths select the same gameplay
bundle independently of text decoding.

## 3. Pack manifest

Conventional filename: `content.json`. Format: `openciv2-content-pack/1`.

| Field | Meaning |
| --- | --- |
| `id`, `revision` | Stable pack ID and positive integer revision. Change revision whenever content/dependencies change. |
| `profile` | Exactly `classic-mge-5.4.0f`, naming the algorithm and identity family. The separate gameplay bundle mode identifies any custom operands; it does not change identity counts or claim classic equivalence. |
| `gameplay` | `{builtin:"classic-mge-5.4.0f",revision:1}`, or `{path,sha256}` selecting a complete `openciv2-gameplay/1` bundle. See [gameplay-format.md](gameplay-format.md). Root packs require it; overlays inherit by omission or replace the whole selection. |
| `defaultLocale` | Nonempty locale tag, such as `en`; also a key in every selected localized component. |
| `compatibility` | Null, or a descriptor for `openciv2-classic-compatibility/1`. Adds mappings not already supplied by the registered profile; no original files are required. |
| `base` | Null for a standalone base pack; otherwise `{id,revision,sha256}` naming the exact parent manifest bytes. |
| `files` | Component descriptors described below. |
| `scenarios` | Array of `{id,world}` defining scenario identities, with an optional `scripts` descriptor (or null) and `ruleSource` selection. World is a descriptor for its F06 world file, or null for an externally supplied world. |
| `resources` | Array of `{id,kind,path,sha256}` for loose media referenced by this pack; kinds `audio`, `image`, `video`. Empty is valid. |
| `provenance` | `{authors,license,notes}`: arrays of author names and notes, plus a nonempty license identifier/statement. It records provenance, not automatic redistribution permission. |

Scenario `ruleSource` is `"host"` (also the default when omitted) or `"package"`.
Host retains the existing hybrid profile's explicitly supplied rule/label loader.
Package installs the resolved native `rules` component and its compatibility
mapping through F03's existing rule installer, without calling that host loader
or importing its labels. The gameplay bundle still supplies formula operands and
declared rule behaviors. Missing or malformed package rules fail without a host
fallback. This selection is part of each scenario row; inherited scenario arrays
retain it, and an explicitly replaced array supplies new rows and defaults.

The archived manifest retains the choice through native owners, F06 scenario
capsules and replay. Saved live rule edits continue to restore their captured
definitions instead of re-normalizing them. Single-player and hotseat entry and
capsule loading use the same source selection; N04's movement doubling remains
at its existing owner boundary. Desktop entry and scenario-capsule loading may
omit the classic-content folder when the selected scenario uses package rules.
This explicitly selects no classic files, even if files with classic names exist
in the save directory. Native text/naming catalogs must still supply their
registered consumers; the rule-source selection does not manufacture a catalog.

A descriptor is `{path,sha256}`. `path` is a nonempty relative UTF-8 path using
`/`, with no absolute prefix, backslash, empty/`.`/`..` component, URI scheme,
ASCII control character (U+0000…U+001F or U+007F), or escape through a symlink
outside the explicitly mounted pack. Hashes are 64
lowercase hexadecimal SHA-256 digits over exact file bytes. A loader resolves
only declared inputs, validates hashes before decoding, and never fetches a URL
from content. Parent packs are resolved from explicitly selected/local registered
packs, with cycle and missing-parent diagnostics.

`files` has these keys:

| Key | Format |
| --- | --- |
| `rules` | `openciv2-rules/1` |
| `cityNames` | `openciv2-city-names/1` |
| `cityPreferences` | `openciv2-city-preferences/1` |
| `text` | Object mapping locale tags to descriptors for `openciv2-text/1`. |
| `encyclopedia` | Object mapping locale tags to descriptors for `openciv2-encyclopedia/1`. |
| `menus` | Locale-to-descriptor object for `openciv2-menus/1`. |
| `documents` | Locale-to-descriptor object for `openciv2-documents/1`. |
| `council` | Locale-to-descriptor object for `openciv2-council/1`. |
| `events` | `openciv2-events/1`; empty events are explicit. |

Loose resource paths obey the same descriptor rules and must be unique; resource
IDs must also be unique. An event's sound ID must name a declared audio resource.
Graphics/fonts selected through the separate asset-package contract do not need
to be duplicated here. An overlay replaces the entire `resources` list when
present and otherwise inherits it; references must resolve in the final selection.

A root pack supplies every manifest field and component, including an explicit
`gameplay` selection, `compatibility: null` and `scenarios: []` when unused. An overlay may
omit a component to inherit it. A present component replaces the entire file;
a present locale entry replaces that entire locale catalog. There is no row,
string or event-list merge. Resolve parents first, then replacements; validate
cross-references against the resulting complete set. Reordering parent discovery
must not select different content. Runtime locale selection chooses the explicitly
requested locale only when all five localized components (`text`, `encyclopedia`,
`menus`, `documents`, `council`) supply it; otherwise use the default locale for
all five. Resolve references within that selected locale. Do not combine missing
messages or dangling label references across languages. Every advertised locale
must provide all five components and the registry's required content for the
supported operations. An incomplete translation is not an advertised locale.

The optional `scripts` descriptor selects a [declared task catalog](scenario-scripts.md).
Loading verifies and archives its sources without enabling execution.

Scenario IDs are unique. A nonnull world descriptor follows the same path/hash
rules as components and is selected explicitly, never by a nearby filename search.
Null declares an external-world entry: its launcher/import operation must bind
validated F06 bytes to that ID before play, or explicitly select F05/W02 generation
with `ruleSource: "package"`. Null alone does not supply a playable world.
For generated entry, package rules and city names are installed before generation
and acceleration. Reactive native events are installed after setup and before
player admission. Generation does not set the Scenario flag, show an S01 briefing
or dispatch ScenarioLoaded. Ordinary turn events then use the existing runtime
callers. Single-player and hotseat generated owners retain the package selection
in their existing native owner formats; classic/F06 capsule reload keeps its
separate load-event and fresh-seed semantics. Desktop package selection offers
random/customized generation for these rows without requiring classic content.
Briefings reference these scenario IDs. A classic file without an embedded native
ID can use Appendix A's scoped filename association after F06 selects its final
alternative. This does not add a field to the classic world file. An overlay
replaces the whole scenarios array when present and otherwise inherits it.

Scenario information-display policy belongs in the semantic encyclopedia model
(§7). Actual source presence, where needed to import/export a classic scenario,
belongs in its compatibility descriptor. Neither sets the world's Scenario flag
or invents a new load path; the owning operation still establishes that context.

Record the resolved manifest/file hashes and adapter versions for replay and
bug reports. A native pack's source or license provenance does not change merely
because a user's original file was converted to JSON. A released standalone
base pack must have independently supplied distributable rules, city names and
prose; this specification does not supply those defaults.

## 4. Rules

Conventional filename: `rules.json`. Format: `openciv2-rules/1`.
Required top-level members are `globalRules`, `advances`, `improvements`,
`wonderObsolescence`, `units`, `terrain`, `governments`, `tribes`, `commodities`,
`orders`, `difficulties` and `diplomaticAttitudes`, plus `format` and optional `extensions`.

These are rule definitions, not runtime snapshots or a transcript of RULES
columns. Names are author-facing; the mechanic owners retain their clamps,
conversions, enabled-before-fixup rule and signed/unsigned consumer views. The
[unit-conversion boundary](#appendix-b-classic-rule-and-name-conversions) explains
how differently expressed fields normalize to the same logical results exactly
once. In particular, `hitPoints: 30` means thirty hit points, not three groups.

Every record in the named collections below has an `id`; all except tribes also
have a `name`. Tribes use the more specific `pluralName`. Wonder-obsolescence
associations are defined separately below. Complete native
files supply the full identity set, including disabled identities. The classic
adapter's short-table defaults can be materialized by a converter; native content
does not hide missing definitions behind file-reader defaults.

| Collection | Required identities in this profile | Additional fields |
| --- | --- | --- |
| `advances` | 100 | `aiValue`, `civilizedAiModifier`, `prerequisites` (exactly two advance references), `epoch`, `category`. |
| `improvements` | 67 | `costRows`, `upkeep`, `prerequisite`. Includes ordinary buildings, spaceship parts, Capitalization, wonders and the None identity. These identities retain their fixed meanings. |
| `units` | 62 | `obsoleteBy`, `domain`, `movementPoints`, `range`, `attack`, `defense`, `hitPoints`, `firepower`, `costRows`, `capacity`, `role`, `prerequisite`, `abilities`. |
| `terrain` | 33 | `movementCost`, `defenseMultiplier`, `food`, `shields`, `trade`; the 11 base terrain identities also require `irrigation`, `mining`, `transformation`. Special-resource identities omit those three fields. |
| `governments` | 7 | `maleTitle`, `femaleTitle`; each ID resolves to its fixed government meaning. |
| `tribes` | 21 | `pluralName`, `adjective`, `leaderNames`, `preferredLeaderGender`, `preferredColor`, `cityStyle`, `personality`, `governmentTitles`. These are reusable tribe definitions, not the eight civilization slots in a running world. |
| `commodities` | 16 | No additional fields. Names label fixed commodity identities. |
| `orders` | 12 | `shortcutHint`: empty or one character in the profile encoding. A label hint does not register a command or keyboard binding. |
| `difficulties` | 6 | No additional fields; names do not define difficulty formulas. |
| `diplomaticAttitudes` | 9 | No additional fields; names do not define diplomacy formulas. |

`leaderNames` is `{male,female}`. `preferredLeaderGender` is `male` or `female`.
`personality` is `{aggression,expansion,civilizationPreference}`, the three F03
traits with their existing AI effects; no heuristic is redefined by these names.
Preferred color and city style retain the profile's logical color/style identities.
`governmentTitles` is the ordered override array described below.

`hitPoints` is an actual HP quantity; the native authoring domain is 0…250 in
multiples of ten. `defenseMultiplier` is an exact nonnegative rational
`{numerator,denominator}` with positive denominator and an integral doubled value
in 0…255; e.g. `{numerator:3,denominator:2}` means ×1.5. Parse and compare rationals
exactly. These native restrictions are explicit; they do not narrow the classic
adapter's off-nominal accepted domain. Unsupported conversion is diagnosed.
`movementPoints` is in whole movement points. `costRows` deliberately remains a
row cost: the live shield-row rule determines its shield value, so replacing it
with a fixed shield total would change behavior when that rule changes.

An advance reference is `{"advance":"id"}` or `{"special":"none"}` or
`{"special":"never"}`. Never conflate None, Never, advance 0, Future Technology
(index 89) and an invalid/unresolved reference. Native unresolved references are
errors. Resolve IDs to indices before running F03's disabled-reference fixup;
do not add acyclicity checks to nominal classic input because a JSON reader
happens to use a graph representation. F03/V03 own graph traversal behavior.

`wonderObsolescence` has exactly 28 objects `{wonder,advance}`. `wonder` refers to
one of the fixed wonder improvement IDs, once each; `advance` uses the reference form above.
Expiry references do **not** pass through disabled-advance fixup.

The profile uses these named domains (classic numeric mapping in Appendix B):

- `domain`: `land`, `air`, `sea`.
- `role`: `attack`, `defend`, `naval-superiority`, `air-superiority`,
  `sea-transport`, `settle`, `diplomacy`, `trade`.
- `epoch`: `ancient`, `renaissance`, `industrial`, `modern`.
- `category`: `military`, `economic`, `social`, `academic`, `applied`.

Convert named domains to their specified logical codes before F03 processing.
Other numeric fields follow their F03 row conversion, including leader color/
style clamps and signed AI modifiers. A classic adapter may admit additional
codes under its declared input profile; native version 1 need not encode every
off-nominal source execution. A converter must reject or report an unsupported
representation instead of silently repairing such data.

`abilities` is a duplicate-free array drawn from `see-two`, `ignore-zoc`,
`amphibious`, `submarine`, `attack-air`, `coast-bound`, `ignore-walls`,
`carry-aircraft`, `paradrop`, `alpine`, `anti-horse-defense`,
`fundamentalism-free-support`, `destroyed-after-attack`, `anti-air-defense`,
`detect-submarines`. Array order is immaterial. Appendix B maps these capabilities
to classic positions. Otherwise unnamed retained flags go in the compatibility
descriptor instead of becoming invented gameplay abilities.

A terrain result is `{"terrain":"base-terrain-id"}`, `{"special":"no-result"}`
or `{"special":"improve-in-place"}`. Irrigation and mining objects contain
`result`, `yieldBonus`, `workTurns`, `aiGovernmentThreshold`; transformation is
just a result. Apply W04's actual admission/behavior to the decoded result rather
than assigning new meaning to an unusual result accepted by F03.

Tribe `governmentTitles` is an ordered array of `{government,male,female}` overrides for
non-anarchy government IDs. Initialize defaults from the government records, then apply overrides
in order; duplicate government overrides retain the last result. Anarchy cannot
be overridden. In-game preservation of old leader data/name cursors is controlled
by the caller, not by replacing the JSON definition or resetting process state.

`globalRules` is an object with exactly these named integer members. They expose
gameplay parameters; F03 supplies their clamps and food-box rounding. Their
listing here is not a JSON member-order requirement:

```text
roadMovementMultiplier, triremeLossDenominator, foodPerCitizen, foodBoxRows,
shieldBoxRows, settlerFoodLowGovernment, settlerFoodHighGovernment,
unhappinessCitySize, unhappinessEmpireSize, aqueductSize, sewerSize,
technologyCostParadigm, transformationWork, monarchyFreeSupport,
communismFreeSupport, fundamentalismFreeSupport, communismPalaceDistance,
fundamentalismScienceLossPercent, productionSwitchLossPercent, paradropRange,
spaceshipMassThrustParadigm, fundamentalismScienceCapTenths
```

These names expose parameters, not new tunables for hard-coded AI, combat,
difficulty or map-generation formulas. Those constants remain specification-owned
code/data, and are not inferred from an original executable at runtime.

## 5. City names and production preferences

`openciv2-city-names/1` contains `civilizations` and `fallbackNames`.
Each civilization is `{pluralName,cityNames}`: its current plural name and an
ordered list of proposed city names. This is a name-based selector: C01 reads the
**live leader's pooled plural label** through the civilization's current tribe
reference and retains that text for the naming attempt. This is distinct from
S03's custom civilization display name; changing that separate display field does
not change C01's selected pool label. Rule-loaded plural labels select matching
lists without a permanent tribe-ID association. Reject ambiguous
plural names under the profile's name comparison. A complete base supplies a
nonempty list for every tribe's starting plural name.

`fallbackNames` is the shared ordered fallback pool. Null means unavailable;
`[]` means present but exhausted. Keep that distinction and C01's cursor lifetime,
wrap, continuation into the fallback pool, two-pass retry, publication truncation
and failure result. A civilization with no matching entry does not acquire a
list through an invented tribe-ID fallback. City names can affect scenario event
matching. Names are nonempty single-line text subject to the profile's declared
admission rules; no uniqueness filter, random suffixes or implicit sorting.

No native entry is a text-file section, and authors do not supply `@STOP` or
header strings. The header-derived result in C01's counter-wrap case remains a
compatibility result, calculated at the boundary described in Appendix B; it
does not require constructing a virtual file or exposing a scanner cursor.

`openciv2-city-preferences/1` contains:

| Field | Meaning |
| --- | --- |
| `humanCityDefensePriority` | `deprioritize` or `unchanged`. The former applies A02's human-city defense preference; the latter retains the incoming preference. It does not globally prohibit defensive production. |
| `buildPreferences` | Ordered improvement IDs for buildable non-wonder projects, at most 32, preserving duplicates. Empty clears the active preference count. |

This is a preference application, not a full settings snapshot. Omission of a
classic NODEFEND section must not reset a retained preference. Appendix B records
the old flag and name-resolution mapping. IDs identify the same build preferences;
the priority list does not change AI heuristics or acquire a cost sort. Diagnose
an ID that cannot round-trip through a classic name collision rather than silently
choosing a different improvement. Initial admission and classic conversion perform
that name-collision check. Restoring an already admitted native owner resolves
its preferences by stable IDs after live improvement renaming; it does not choose
a different slot or treat restoration as a new classic conversion. Missing IDs,
invalid slots, malformed catalogs and incomplete base starting-name coverage still
fail. Desktop native composition applies both selected components and does not
first read or apply classic CITY/CITYPREF resources. Other hybrid classic content
inputs remain until their separate native consumers are complete.

## 6. Text and interaction catalogs

These five content forms cover messages/labels/help/facts, menus, documents,
council dialogue and (§7) encyclopedia topics. The [per-file inventory](text-resources.md)
identifies each classic input and its native destination. All require `format`
and `locale`, matching the manifest key; optional `extensions` follows §2.
Empty collections are explicit, and do not establish completeness for an operation
that needs their content. New prose and layout are permitted; selected authored
scenario text, information, choices and effects must survive conversion.

### 6.1 Text and interaction catalogs

Format `openciv2-text/1` requires `labels`, `messages`, `helpTopics`, `facts`
and `productionAdvice`.
IDs are unique within each collection. Cross-references identify their collection;
menus reference labels, and briefings reference messages.

Labels are `{id,text}` objects; text is a literal string. Messages have
`{id,parameters,body,choices}`, with optional `title`, `inputs` and `defaults`.

- `parameters` maps names to `text`, `integer` or `boolean`. They are values
  supplied by a registered semantic interaction, never expressions to execute.
  Parameter names are case-sensitive and permit registered camelCase names such
  as `launchDate` and `discoveryTurns` (`[a-z][a-zA-Z0-9_.-]*`). Catalog and rule
  IDs retain their separate lowercase identity grammar.
- `body` and `title` are arrays of text runs. A run has exactly one member:
  `{"text":"literal"}` or `{"parameter":"declared-name"}`. Newlines are literal
  `\n`; integer parameters render in base ten with a minus sign when needed.
  Boolean parameters are control values and cannot appear in text runs. The
  owner can supply preformatted text parameters for dates, units, hexadecimal
  values or other P04 formatters. No implicit separators, recursive expansion
  or executable templates. Authored text is not evaluated a second time.
- `choices` is an ordered array of `{id,label}`; label is text runs. These are
  registered semantic choices, including ordinary options and custom completion
  buttons. A choice ID does not itself imply a numeric classic result. Code owns
  availability, target/actor identity, result mapping and mutations.
- `inputs` defaults to `[]`. Each item is `{id,kind,label}`, with optional
  `initial` and `maxLength`. Kind is `text` or `checkbox`; label is text runs.
  Initial is `{"literal":value}` or `{"parameter":"name"}`, with string/`text`
  for a text input and boolean/`boolean` for a checkbox. Text-only `maxLength`
  is a positive integer in the operation's declared length unit (classic encoded
  bytes when that is its domain), not an assumed Unicode character count.
- Optional `defaults` is `{choice}` where choice is a declared choice ID or null.
  An omitted input initial/default choice inherits the owner-supplied value;
  null means no resource-requested selection. The operation registry specifies
  when authored defaults may apply. P04's original-empty-input and zero-choice
  gates belong to decoding the classic resource, not a required frontend state
  machine. Defaults do not overwrite accepted game values or submit a command
  merely by receiving focus.

Input IDs are unique within a message, as are choice IDs. Validate parameter
references and types in every run/initial. The registry constrains semantic input
types, length domains, automatic defaults, accepted effects and any actual
cancel/protocol response. Resources cannot create a command, widen a mechanic's
input domain or change a network reply. The frontend may redesign navigation and
interaction, retaining choice/input identities at acceptance. The array order
is authored order, not mandatory screen order. Widget type, modal state and
draft publication on cancellation are not part of this file format. A cancelled
local draft can be discarded; an already accepted game operation keeps its
effects under its owner. This follows X01/P04's presentation policy.

A message may also be a fragment: callers can append an ADVICE body to its
MILITARY/DOMESTIC header, append dynamic eligible choices to a prompt, or build
a PEDIA detail page from facts. Keep authored fragment meaning and any order
needed to interpret its text, not the original sequence of buffer appends.
Bind current query values at the semantic interaction boundary; a converter
cannot freeze a game query result into its content file. UI appends, measurement
and drawing create no game callbacks or partial game publications. The registry
states meaningful parameter binding and accepted-operation boundaries.

A help topic is `{id,subject,parameters,body}`, where body uses the same text
runs and parameters as a message. Subject is exactly one of `{"globalRule":key}`,
`{"rule":id}` or `{"interaction":id}`. These identify a named global parameter,
a rule definition or a registered operation. No source row number is required.
A fact is `{id,parameters,body}`; its semantic ID identifies text selected by an
owning rule, e.g. an alpine unit's movement fact. Fact definitions do not supply
new predicates or replace computed rule information. Presentation order comes
from the operation's semantic field order, not the array order of these catalogs.

The registry binds semantic requests to IDs and declares the required parameter,
input, choice, help and fact coverage for supported operations. Named help topics
replace DEBUG's ordered parameter descriptions; named facts replace PEDIA's
capability/fixed-fact rows. Appendix A maps the indexed legacy input during
import/export. Authors need neither numeric label indices nor classic filenames
in these catalogs. Unknown unused content may be retained, but cannot create a
new executable operation. Missing required semantic content fails native pack
validation.

#### Calendar labels

The P04 native date registry uses literal `calendar.before` and `calendar.after`
labels for annual dates, and `calendar.january` through `calendar.december` for
monthly dates. Each operation reads the complete selected annual or monthly set
from the selected text locale; the other set is not required until consumed.
Missing labels, duplicate IDs and malformed selected rows fail explicitly.
Empty strings and classic-looking markers remain literal. Unused label payloads
remain opaque, but their IDs must be unique.

F04 converts turns before P04 formats the result. Annual dates use the absolute
value followed by the before/after label (zero uses after). Monthly dates retain
P04's signed month indexing and integer year division, including its zero and
negative-value behavior. The native reader supplies the existing formatter's
labels without changing game state or random streams. S01 formats 2000 directly
when maximum turns is zero, including in a monthly scenario.

Native scenario briefings and prepared advisor headings use these labels without
reading installed classic labels. Retained reports keep their already formatted
heading; subsequent preparations use the archived native locale. This does not
replace other classic startup resources or supply a complete standalone catalog.

#### Barbarian ransom messages

The W06 native consumer reads the selected locale's `barbarianRansom` at an
eligible affordable human encounter. This optional catalog field is required
when that consumer runs; omission fails explicitly instead of falling back to
classic files. Its value is either null or an ordered array of message IDs:

- Null models an absent `CITY/BARBARIANS` section and ends the barbarian chooser.
- An empty array models a nonpositive classic count and continues ordinary
  neighbor/attack processing without a ransom offer.
- A nonempty array selects index `(3*y + 5*x) % count` using the actual city's
  nonnegative map coordinates. Repeated IDs are allowed and retain their weight.

Every referenced message must resolve to an informational fragment with no
parameters, choices, inputs or non-null default choice. Optional title and body
are joined by a newline when both are nonempty. The selected result may be empty
and is limited to 65,536 characters. Text is literal, including classic markers;
W06 supplies the city name, demand, private recipient and Refuse/Pay actions.
Unreferenced message bodies stay opaque, although message IDs remain unique.
Null/empty selections do not read message payloads. The registry rejects invalid
native coordinates rather than recreating the classic retained count-line case.

```json
"barbarianRansom": ["ransom.first", "ransom.second", "ransom.third"]
```

Native scenario owners and their restored/replayed local gameplay use this
provider. The common native catalog/resource archive retains the mapping and
messages; no additional save component or pending-operation support is implied.

#### City espionage and revolt option labels

The V06 desktop profile registers these literal labels in the selected text
locale. Code owns choice availability, order, reply values, prices and effects.

| Label ID | V06 use |
| --- | --- |
| `espionage.city.embassy` | Establish embassy |
| `espionage.city.investigate` | Investigate city |
| `espionage.city.steal` | Steal technology |
| `espionage.city.sabotage` | Sabotage city |
| `espionage.city.poison` | Poison water |
| `espionage.city.plant-nuclear` | Plant nuclear device |
| `espionage.city.incite` | Incite revolt |
| `espionage.spy-annotation` | Literal suffix for a Spy's embassy/investigation labels |
| `espionage.revolt.cancel` | Decline payment |
| `espionage.revolt.ordinary` | Ordinary payment when no treaty incident applies |
| `espionage.revolt.incident` | Single payment with the existing treaty-incident branch |
| `espionage.revolt.double` | Double payment when offered by V06 |

City entry reads all eight mission labels, including currently hidden choices,
after publishing Contact. The affordable human revolt branch separately reads
all four revolt labels. A missing revolt label does not prevent an embassy or
investigation. Missing required labels, duplicate label IDs, non-string selected
text or extra selected-label fields fail explicitly at that owning read; no
classic-host fallback occurs. Empty strings and substitution markers are literal,
and the Spy suffix includes its authored spacing. Unrelated label payloads remain
opaque to these consumers. These labels do not replace the owner-computed city,
unit, actor, price or subsequent mission information, nor do they introduce new
actions or change the supported native pending-save domain.

#### City-turn notices

The C04–C06/C08/W05/V07 desktop presenter reads the selected locale's messages
below. All IDs have the prefix `city-notice.`; only the reached message is
required. Parameters have type `text`; each message may declare/use a subset.

| ID suffix | Permitted parameters |
| --- | --- |
| `famine-support`, `famine-route` | `city`, `detail` |
| `famine-population`, `food-shortage`, `disorder`, `restored`, `celebration`, `celebration-ended`, `pollution`, `meltdown`, `worker-overflow` | `city` |
| `growth-halted`, `unit-built`, `invalid-build`, `bad-space`, `improvement-built`, `support-shortage` | `city`, `item` |
| `production-upgraded` | `city`, `previous`, `item` |
| `manhattan`, `no-further-parts` | `item` |
| `wonder-built` | `city`, `item`, `adjective` |
| `almost-wonder` | `item`, `adjective` |
| `capital-moved` | `city`, `adjective` |
| `astronauts` | none |
| `revolt` | `city`, `government` |
| `in-hock` | `city`, `item`, `gold` |
| `launched` | `plural`, `arrival` |

`city` is the supplied city name (including the retained name after a producing
city disappears). `item` is the caller's displayed unit/building/part name;
`previous` is the old unit name for a production upgrade. `detail` is the
threatened support unit or food-route destination. `government` is the named
fallen government. `gold` is the invariant decimal sale credit. `adjective` and
`plural` are the caller's civilization names. `arrival` uses the selected native
calendar labels and the supplied arrival year, with monthly formatting only when
scenario mode is active and its year increment is negative.

Choices/inputs must be empty and `defaults.choice`, when present, must be null.
A nonempty title precedes a nonempty body with one newline. The assembled notice
must be nonblank and at most 65,536 UTF-16 code units. Unicode, percent tokens,
carets and inserted parameter values stay literal. Duplicate IDs, a missing
selected message, unknown/wrongly typed parameters, unavailable referenced values
or interactive content fail explicitly; unrelated payloads remain opaque.

Core keeps notice eligibility and timing. Ordinary city information is private
to its owner and is suppressed during autoplay before catalog lookup. Explicit
wonder/capital/space announcements keep their existing viewer or supplied
recipient. Catalog errors do not roll back already applied effects; the owning
operation retains its existing failure policy. Native owners restore the archived
catalog reader, and replay uses the same selection. This adds no pending-save
admission or classic GAME section mapping and supplies no full locale catalog.

#### Global and civilization-turn notices

The F04/W05/W06/A08/V04 presenter registers 18 informational messages prefixed
`turn-notice.` in the selected native text locale:

| ID suffix | Permitted text parameters |
| --- | --- |
| `war-ended` | `first`, `second` |
| `fear-warming`, `global-warming` | none |
| `uprising`, `large-uprising`, `gunpowder-uprising`, `industrial-uprising`, `modern-uprising`, `fanatic-uprising` | `city`, `x`, `y` |
| `border-terms`, `border-near-city`, `border-admire-city` | `plural`, `city` |
| `withdrawn-one`, `withdrawn-many` | `adjective`, `count` |
| `senate-scandal` | `adjective` |
| `border-violation` | `adjective`, `plural` |
| `casualty-one`, `casualty-many` | `count` |

`first` and `second` are the two civilizations' plural names in caller order.
`plural`/`adjective` name the border's owner. `city` is the supplied city name;
`x`/`y` are the uprising's map coordinates. `count` is the withdrawal unit count
or newly reported casualty count. Numbers use invariant decimal text. Counts
equal to one select the singular message; other counts select the plural one.

Only the reached message is required, and it may declare/use a subset of its
parameters. Informational fragment validation, literal rendering and the 65,536
UTF-16-unit nonblank bound are the same as [city notices](#city-turn-notices).
Content cannot add choices or change eligibility, visibility or recipients.
Warming/war-ended notices retain the current viewer; uprising/border/casualty
notices retain the supplied recipient. Core autoplay and revelation gates precede
lookup. Missing selected text fails under the owning operation's existing policy,
without rolling back warming terrain changes or an already applied withdrawal.
Restored owners and replay use the archived native selection. No new pending-save
domain or classic GAME mapping is implied.

#### Government decisions

The V02/V03 native consumer registers three prompt fragments:

| Message ID | Permitted text parameters |
| --- | --- |
| `government.selection` | none |
| `government.revolution` | `current` |
| `government.advance-revolution` | `current`, `proposed` |

`current` and `proposed` are the government names supplied by the existing
caller. A fragment may declare/use a subset of its parameters. Titles, bodies
and inserted values are literal, including Unicode, percent tokens and carets.
A nonempty title precedes a nonempty body with one newline. Choices/inputs must
be empty and any `defaults.choice` must be null. Rendered prompts must be
nonblank and at most 65,536 UTF-16 code units. Missing selected fragments,
duplicate IDs, invalid parameters or unavailable referenced values fail explicitly.

Both confirmation branches also require literal labels
`government.start-revolution` and `government.keep-current`, each nonblank and
within the same bound. The selection branch does not read those labels: its
available government identities and names come from installed rules. Labels do
not select replies or defaults. The player revolution retains Start=0/Keep=1;
the research-triggered offer retains Keep=0/Start=1. Cancellation, eligibility,
private recipients and setters remain with the owning operations.

Existing government-selection and scenario-grant checkpoints retain the prepared
prompt/options exactly, including accepted responses; restoration does not
re-render them. Missing text does not roll back an advance already granted before
its revolution offer. A pending ordinary player revolution remains unsupported
by native owner saves. This binding adds no checkpoint format or admission and
does not qualify the separate rate-dialog text or classic GAME section mappings.

#### Rate reports and controls

V02 rate decisions use `rates.overview`, `rates.adjustment` and `rates.hold`.
Each admits text parameters `government`, `tax`, `science`, `luxury`, `income`,
`upkeep`, `research`, `discoveryTurns`, `maximum` and `hold`. The adjustment
fragment additionally admits `rate`. Government is the installed name; numeric
values are invariant decimal strings, with tax/science/luxury/maximum expressed
as percentages. Income, upkeep, research and discovery turns come from the
operation's prepared report. They are not recalculated by text rendering.

`hold` is the selected literal label `rates.none`, `rates.tax`, `rates.science`
or `rates.luxury`. The adjustment's `rate` uses the corresponding named rate
label. Only labels reached by the current menu are required. Overview choices
use `rates.apply`, `rates.adjust-tax`, `rates.adjust-science`,
`rates.adjust-luxury` and `rates.choose-hold`, in numeric reply order 1–5.
The hold menu uses `rates.no-hold`, `rates.hold-tax`, `rates.hold-science` and
`rates.hold-luxury`, in numeric reply order 0–3. Adjustment options use the
`rates.percentage` fragment with text parameter `percentage`, rendered for each
admitted value from zero through the captured cap. The reply remains the number
of tenths; authored percentage labels never determine its value.

All selected labels and rendered fragments must be nonblank and at most 65,536
UTF-16 code units. The noninteractive fragment rules above apply, including
literal substitutions, no authored choices/inputs/defaults, and explicit errors
for missing selected content. Unreached menu content is not required. A fragment
may use a subset of its permitted parameters.

The existing rate decision retains its prepared text/options with its draft,
report and shared holds. Repainting/restoring the same decision does not reread
the catalog or repeat preview effects. A later accepted menu transition prepares
new text from archived selected content. Text failure retains earlier government,
normalization and preview effects; it does not apply an unaccepted draft. This
consumer adds no checkpoint format or pending-operation admission. Ordinary
classic owners retain their existing wording; classic GAME bindings remain open.

#### Research navigation

V03 uses selected `research-navigation.*` message fragments for the following
navigation surfaces. Only fragments reached by the current choice are required;
forced selection does not read the ordinary `choice` prompt.

| Suffix | Permitted text parameters |
| --- | --- |
| `choice`, `goal`, `help` | none |
| `forced-choice` | `civilization` |
| `help-option` | `name` |
| `future-option` | `name`, `number` |
| `prerequisite-option` | `name`, `prerequisite` |
| `research-path`, `steal-path` | `name`, `path` |
| `no-research-path`, `no-steal-path` | `name` |
| `goal-action`, `browse-advances`, `browse-units`, `browse-improvements` | none |
| `none`, `back`, `continue` | none |

All are noninteractive fragments: native content supplies wording, while the
operation keeps option identities, order, Help/category encodings, explicit None,
cancellation rules, illustrations and reference targets. Names are supplied by
the caller; future numbers use invariant decimal text. `path` is the caller's
ordered, comma-separated list of formatted option names. A `help-option` receives
the already formatted option label as `name`. Literal percent tokens, carets and
Unicode remain literal. Rendered title/body combinations must be nonblank and at
most 65,536 UTF-16 code units; the existing fragment rules reject authored
choices/inputs/defaults, unknown parameters and unavailable referenced values.

The provider caches parsed fragments for its immutable selected pack on the
session lane; it does not cache operands or rendered text. Existing retained
research choices save their prepared prompt/options and captured Help operands.
Restoration does not reroll the recommendation or reinterpret accepted input.
Native failure does not silently fall back to classic wording. Ordinary/classic
owners retain their existing prose. Research notices/advice and the rule-derived
P08 Help fact body use the following separate binding. Full catalogs and classic
section mappings remain open. This adds no checkpoint schema or pending admission.

#### Research notices and rule-derived Help

Native V03 completion, acquisition and advice, plus P08-derived research Help,
use selected `research-information.*` message fragments. These are informational
fragments with the same strict literal-run, selected-locale and no-input rules as
research navigation. Only the selected branch is read; missing native content
fails at its existing presentation boundary and never falls back to stock prose.

| Suffix | Permitted text parameters |
| --- | --- |
| `completed` | `name` |
| `transform` | `name` |
| `fortress` | `name` |
| `airlift` | `name` |
| `railroad` | `name` |
| `farmland` | `name` |
| `paradrop` | `name`, `range` |
| `advice` | `name` |
| `advice-unlocks` | `name`, `items` |
| `advice-following` | `name`, `items` |
| `acquired` | `civilization`, `name` |
| `acquired-from` | `civilization`, `name`, `source` |
| `unlocks` | `items` |
| `emissary` | `civilization`, `name` |
| `barracks` | `name`, `count`, `value` |
| `golden-age` | `city`, `civilization` |
| `wonder-expired` | `name`, `city`, `advance` |
| `revolution` | none |
| `none` | none |
| `requires` | `prerequisite` |
| `allows` | `items` |
| `also-requires` | `name`, `prerequisite` |
| `cost` | `cost` |
| `no-cost` | none |
| `combat` | `attack`, `defense`, `hitpoints`, `firepower` |
| `movement` | `movement` |
| `obsolete` | `prerequisite` |
| `no-entry` | none |
| `maintenance` | `upkeep` |
| `expires` | `prerequisite` |

`name` is the applicable installed subject name; completion and advice format
future counters through `research-navigation.future-option`. `items` preserves
Core order, joined with comma-space. Advice items use research option labels;
acquisition unlocks use their captured names. `civilization` is the supplied
civilization/adjective operand, and `source` is the captured acquisition source.
`advance` on `wonder-expired` is the discovering advance. All numeric operands
are invariant decimal text. Paradrop alone supplies `range`.

Reference pages use the installed `EncyclopediaRuleFacts` values, including their
cost/movement/health conversions. Subject names and newline-separated fact rows
retain the existing layout. `none` formats absent prerequisites; `no-cost`
handles a unit without a cost; `also-requires` formats a dependent with its
other prerequisite. Slot-zero improvements use `no-entry` and no encyclopedia
target. These brief pages also serve the Foreign Minister's advance Help and
research tutorials; full authored Civilopedia descriptions remain separate.

The provider caches parsed fragments only. A fragment and a composed notice/page
must each fit 65,536 UTF-16 code units. Notices retain their existing recipient,
visibility, effect ordering and failure prefix. Already prepared Help pages and
published notices survive native owner restoration without new catalog reads,
new discovery effects or recommendation draws. This binding adds no new pending
operation support and makes no classic text mapping or complete-catalog claim.



#### Foreign Minister and embassy reports

P07 uses selected `foreign-report.*` message fragments for Foreign Minister
navigation, embassy facts and the S02 negotiation-veto notice. These are
noninteractive literal fragments: the report owner retains every numeric reply,
private recipient, prepared model, appraisal and explicit refresh. The following
suffixes declare only the listed text parameters.

| Suffix | Permitted text parameters |
| --- | --- |
| `heading` | none |
| `intelligence-option` | `name` |
| `attitude-option` | `name` |
| `contact-option` | `name` |
| `refresh-foreign` | none |
| `close` | none |
| `power` | `number` |
| `reputation` | `number` |
| `no-contacts` | none |
| `contact-row` | `title`, `leader`, `name`, `attitude`, `treaty` |
| `treasury` | `number` |
| `no-embassy` | none |
| `military` | `number` |
| `unavailable` | none |
| `no-intelligence` | none |
| `back-foreign` | none |
| `refresh-intelligence` | none |
| `browse-advances` | none |
| `current` | `name` |
| `attitude-prompt` | `title`, `leader`, `name` |
| `back-intelligence` | none |
| `known-advances` | `name` |
| `back-advances` | none |
| `negotiation-denied` | none |
| `intelligence-heading` | `title`, `leader`, `name` |
| `attitude-treaty` | `attitude`, `treaty` |
| `government-capital-gold` | `government`, `capital`, `number` |
| `none` | none |
| `traits` | `items` |
| `aggressive` | none |
| `peaceful` | none |
| `civilized` | none |
| `militaristic` | none |
| `expansionist` | none |
| `perfectionist` | none |
| `research` | `name` |
| `relation` | `treaty`, `title`, `leader`, `name` |
| `cities` | `items` |
| `capital-city` | `name` |
| `building-wonder` | `name`, `wonder` |
| `advances` | `items` |
| `advance-known` | `name`, `category`, `epoch` |
| `advance-unknown` | `name`, `category`, `epoch` |
| `treaty-none` | none |
| `treaty-war` | none |
| `treaty-alliance` | none |
| `treaty-peace` | none |
| `treaty-ceasefire` | none |
| `category-military` | none |
| `category-economic` | none |
| `category-social` | none |
| `category-academic` | none |
| `category-applied` | none |
| `epoch-ancient` | none |
| `epoch-renaissance` | none |
| `epoch-industrial` | none |
| `epoch-modern` | none |

Names, government and attitude descriptions come from the prepared report and
installed rules. `number` is invariant decimal text. `power` receives the existing
clamped rank 1–7 and `reputation` the existing clamped level 0–7; native packages
supply their own wording without consulting classic indexed labels. Ordinary and
classic owners retain their indexed-label presentation. `items` preserves the
prepared order with comma-space separators. Category/epoch values outside their
named enum domain retain the existing raw numeric display.

`capital-city` wraps a city name before an optional `building-wonder` wrapper.
Known/unknown advance fragments receive already formatted category and epoch
names. `none` represents an absent capital or research target. Trait fragments
are read only for the corresponding ±1 trait values. Military and treasury
fragments are read only when the owning report admits those fields; lack of an
embassy never triggers an intelligence report lookup. No fragment creates an
extra disclosure permission.

Each rendered fragment and composed native report is bounded to 65,536 UTF-16
code units. Unknown parameters, unavailable referenced operands, interactive
controls, blank text and duplicate IDs are rejected. Missing reached native text
fails without a stock fallback, preserving already completed report appraisal or
event actions. Prepared report text/options survive existing owner checkpoints;
rendering and repaint do not repeat appraisal. V05 audience/conversation text is
a separate consumer, and this profile adds no pending-operation admission.


#### Throne-upgrade fragments

The P09 desktop profile registers messages `throne.introduction` and
`throne.selection` in the selected text locale. Both are required when the native
throne consumer is reached, with empty `parameters`, `choices` and `inputs` (the
latter may be omitted). If present, `defaults.choice` must be null. Each fragment
uses literal title/body runs; a nonempty title precedes a nonempty body with one
newline. Empty bodies remain empty, and classic substitution markers are literal.
Each assembled fragment is limited to 65,536 UTF-16 code units. Duplicate message
IDs, absent required fragments, parameter runs or interactive content reject;
unrelated message payloads remain opaque to this consumer.

F04/P09 owns whether an upgrade is offered, earned progress, eligible piece and
decoration choices and the explicit decline action. Authored fragments cannot
add choices, select a default upgrade or change mutations. Native packages retain
their text after the scenario-mode flag is disabled; P09 still suppresses upgrades
while that flag is enabled and does not admit hotseat upgrades. At an admitted
upgrade the owner reads both fragments once, after progress has been awarded and
before publishing the private prompt. Bad selected content fails without undoing
that progress or substituting classic prose. Native restoration retains the
prepared fragments and private choice; replay uses the archived text selection.
This profile does not qualify the other runtime message families.

#### Ending narratives

The P10/V08 desktop consumer registers four informational messages in the
selected text locale. Only the reached ending is required:

| Message ID | Permitted text parameters |
| --- | --- |
| `ending.defeat` | `ruler`, `advance` |
| `ending.arrival` | `ruler`, `launchDate`, `arrivalDate`, `population`, `civilization` |
| `ending.competing-arrival` | Same as arrival |
| `ending.conquest` | `ruler` |

All declared parameters have type `text`; a fragment may declare and use a
subset. `advance` is the lowercased name of the defeated civilization's first
known advance in index order. If none exists, a fragment that references it
fails rather than inventing a name. `civilization` is the arriving civilization's
adjective. `ruler` identifies the ending's civilization, except competing arrival
uses the local ruler. Dates use the package's selected annual/monthly calendar
labels. `population` preserves P10's raw counter followed by `0,000` (including
`00,000` for zero); the separate summary displays the numeric population.

Choices and inputs must be empty; `defaults.choice`, if present, must be null.
A nonempty title precedes a nonempty body with one newline. Literal Unicode,
classic token markers and inserted parameter values undergo no further expansion
or uppercase conversion. An empty fragment remains empty. Duplicate IDs, absent
selected messages, unknown/wrongly typed parameters and interactive content fail.
The assembled narrative and final summary-plus-narrative each have a 65,536
UTF-16-code-unit bound. Unselected message payloads remain opaque.

V08 captures the prose once at the private outcome boundary. Native catalogs
never fall back to classic captions; malformed selected content reports a failure
while V08 still performs its history/scoring/continuation tail. Conquest history
is supplied by the summary, independently of this narrative; native prose needs
no classic SLAM animation tail input. Native owner archives and replay retain the
selected catalog. Saving during an outcome remains unsupported. Ending artwork and the distinct classic no-video CENTAURI prompt are separate consumers.

Optional video resources `ending.defeat-video` and `ending.arrival-video` bind
those two semantic endings. A declared resource must have kind `video`; absent,
empty or wrongly typed input produces a media-unavailable diagnostic while the
outcome remains operable. The admitted player decodes the complete resource
from frame zero, with embedded audio where supported. The native catalog never
borrows a classic/stock movie. Competing arrival and conquest have no video ID
in this profile. Only an authenticated current ending notice can expose its
resource to the desktop player. Playback completion, failure, Skip and Replay
leave Continue and V08 game effects with their owner.

Optional resource `spaceship.launch-video` supplies the P07/V07 launch presentation.
It must have kind `video`. The complete resource plays from frame zero, with
embedded audio where supported; missing, empty or invalid selected content reports
unavailability without borrowing a classic movie. Only the authenticated current
accepted-launch interaction can expose it. Skip and Replay affect media only;
Continue resolves the retained launch stage and V07 applies the accepted launch
once. A timeout/cancel delivered to this stage also completes the accepted launch;
it does not withdraw the earlier confirmation. Pending launch saves are rejected.

### 6.2 Production advice

`productionAdvice` is `{headings,recommendations,wonderMessage,defaultMessage}`.
Headings is `{military,domestic}`, each a message ID. Recommendations is an array
of `{productionName,message}` keyed by the proposed unit/building's live display
name; reject ambiguous duplicate keys under the profile's name comparison.
`wonderMessage` and `defaultMessage` are message IDs. All references resolve
within this text catalog and satisfy the P06 advice interaction's parameter types.

The implemented desktop profile compares native recommendation names with
ordinal case-insensitive comparison. Advice fragments may declare the text
parameter `name`, bound to the live recommended item's display name. Heading
and body text runs concatenate internally; nonempty heading and body are
separated by a newline. An authored body title overrides a heading title.
These informational fragments require empty choices and inputs; if `defaults`
is present, its `choice` is null. Missing referenced messages, duplicate IDs,
ambiguous names, undeclared parameters and interactive fragments fail validation
when this consumer is selected. Unrelated message content remains opaque to this
consumer. This does not establish completeness of the entire text catalog.

Classic advice retains F03's selected name comparison and P04 expansion. Both
adapters use managed section/name strings (an explicit enlarged-string profile)
rather than reproducing the original bounded scratch overflow. The desktop
publishes military then domestic advice in the actor's private Messages feed;
it retains the A02 command result/effects and does not rerun the chooser during
observation, painting or native restoration. New desktop resource archives
capture both classic ADVICE lookup layers, including absences. Older archives
still load; requesting an advice resource never captured in them fails explicitly
rather than reopening an external source.

P06/A02 still choose the recommendation. P06 composes its heading and selected
body, selects the general wonder message where specified, and falls back to the
default message on a name miss. This name-based rule is observable and stays
explicit; replacing it with an unconditional unit-ID lookup would change behavior
on renaming. Science advice and other fixed interactions use their registered
message IDs. Appendix A owns ADVICE section spelling and fallback addresses.

Classic-selected resources retain F03/P04 lookup, Append/PreserveBlank, live
substitutions, DEFAULT/LENGTH meanings and fallback. Native parser-buffer
publication is reference only; X01 permits staged decoding. Their
adapters translate semantic requests to source addresses. Native consumers do not
construct `@` keys or execute a line parser. A converter must diagnose unsupported
used constructs, retain the classic selection or reject conversion explicitly;
it cannot substitute stock text or freeze a live value into a message.

### 6.3 Menus

Format `openciv2-menus/1` contains `menus`, an array of `{id,label,items}`.
Label references a text-catalog label ID. Items form an ordered tree:

| Kind | Required fields besides `kind` | Meaning |
| --- | --- | --- |
| `action` | `id`, `action`, `label` | Stable entry ID, registered semantic action ID, text label ID. |
| `submenu` | `id`, `label`, `items` | Nested group with ordered items. |
| `separator` | `id` | A grouping boundary, no command. |

Menu IDs and all entry IDs within a menu are unique. Action identity is independent
of entry position, localized label, shortcut spelling and platform command ID.
No predicates, command numbers or executable handlers are authored here. P05 and
the operation owner supply enabled/hidden/checked state, dynamic item insertion,
mutable labels, retained update fields, command routing and authority. Catalog
labels are initial text; a permitted live label change is not undone on repaint.
Validate the action set against the registered menu surface; missing required
actions or an unknown action is an error. Availability is never inferred from
presence in a file. Platforms may regroup entries while keeping every available
action reachable and preserving behaviorally significant option order/results.

Classic MENU mapping is specified in Appendix A and P05. The distinct companion
map-editor surface can use this tree format, but needs its own registered actions;
representing its labels is not a claim that its executable has been implemented.

#### Current desktop menu surface

The [desktop command registry](../m5a-commands.md#command-availability)
determines which actions the current host supports independently of its
visible buttons. The M5 content action IDs and validation rules still apply.

After validation, the exact shipped English tree uses the desktop's nine
P05 groups, with supplemental actions under More and Local. The same layout
is available without a selected menu resource. A different valid native
tree keeps its own labels, order and repeated actions. Commands alongside
it provides the nine groups, including routes with distinct arguments
such as the different advisor reports. This presentation leaves saved
catalogs unchanged. Classic MENU supplies its own captions when selected.

The main desktop game consumes selected native menus through `NativeMenuContent`.
The registered action IDs are `desktop.` followed by a control identity from
[`DesktopMenuActions`](../../src/OpenCiv2.App/DesktopMenuActions.cs). For example,
`desktop.save`, `desktop.end`, `desktop.city.found`,
`desktop.civilization.rates.edit`, `desktop.move.0` and `desktop.editor` route to
existing Save, End turn, founding, rate adjustment, northeast movement and editor
handlers. Movement/work arguments belong to the registry, never the catalog.
The complete registry includes Game, Orders, Movement, Terrain, City, Reports,
Tools and Help controls; authored trees may regroup or repeat those actions.
Entry IDs remain separate from action IDs, so reordering does not change dispatch.

Every registered action whose control exists for that desktop owner is required
in its selected menu tree, including currently disabled or hidden controls.
Optional host controls may be declared even when absent: those entries remain
hidden and acquire no authority. Unknown actions and missing required actions
produce a visible menu-content diagnostic. Other existing controls remain usable;
an invalid selected tree never silently substitutes the built-in tree.
Ordinary owners without native content use the application's existing control
labels and registered grouping. Original `MENU` decoding is a separate adapter
and is not supplied by this native binding.

Labels are displayed literally, including underscores and classic-looking tokens.
Only an actual live control-label transition replaces the initial authored label;
repaint does not reload it. Availability comes from the same controls and owner
as the existing route, followed by ordinary command admission. Opening a menu
captures client and target context; stale context, detached controls and outgoing
seat controls cannot dispatch. Save remains reachable during admitted pending
choices. Menu trees add no retained gameplay state: the existing content archive
preserves the selected source and locale. Desktop reader budgets are 4,096 total
menu/entry nodes and 16 item nesting levels, additionally constrained by the
shared JSON byte/depth limits.

### 6.4 Scenario briefings and credits

Format `openciv2-documents/1` requires `briefings` and `credits` arrays.
A briefing is `{id,scenario,message}`. Scenario references a scenario ID declared
in the manifest; message resolves in the same locale's text catalog. Its
registered S01 interaction supplies scenario name, technology paradigm and
formatted start/end values. Briefings do not infer identity from a filename.

Use the final selected world's associated scenario identity, including after
F06 alternative selection. Reject duplicate briefing associations for an identity
in one locale. Missing briefing takes S01's generic ScenarioLoaded branch; it
does not alias another scenario. Title, active-unit/objective sprite admission,
accept/reselect result and load/setup mutations remain S01. Appendix A describes
classic filename association, including text with no bundled matching world.

A credits record is `{id,blocks}`. Blocks are ordered `{"kind":"heading","text":s}`,
`{"kind":"text","text":s}` or `{"kind":"blank"}`. Text is literal; repeated/empty
lines are not dropped. Headings are semantic emphasis, not a specific color or
font. The registered About choices select credits by ID; the standard profile's
selectable identities are `base`, `multiplayer`, `fantastic-worlds`, `scenarios`.
Native content provides appropriately attributed, independently supplied credits
for those choices and can add `openciv2` or pack-specific records. It need not
repeat original names when crediting replacement work. Classic mode/file numbers
and heading markers belong in Appendix A. Selected imported credits retain their
authored lines; completion/cancellation/polling remain P10/P05 behavior. Scrolling,
line caches and decorative backgrounds are optional presentation. Documentation
files are not implicitly added to runtime credits.

The implemented [S01 briefing interaction](scenario-briefing-profile.md) registers
its parameter and choice IDs and records the current hybrid desktop selection.
This consumer does not imply completeness of the other native text operations.
The desktop P10 credits consumer validates the selected locale's credits records
and presents the four registered IDs plus authored extra records. Missing records
produce an unavailable result; empty records are valid. It does not require or
validate S01 messages, and does not establish full standalone-catalog coverage.

### 6.5 Conditional council content

Format `openciv2-council/1` contains `eras` and `anarchy`. Eras is an array of
`{era,opinions}`, using unique era identities `early`, `middle`, `late`. P09's
existing era calculation selects them; these names introduce no calendar thresholds.
Each opinion has `{advisor,opinion,opening,start,dialogue}`. Advisor is `military`,
`science`, `economic`, `foreign` or `domestic`; opinion is the named result in
Appendix C. Complete content supplies all 34 opinions per era. The names identify
P09's results; they do not redefine its opinion priorities or AI decisions.
Opening is `{caption}` with an optional clip; caption is literal text.

Dialogue is an object mapping step IDs to the following records. Start names
its first step. All references must resolve, all steps must be reachable, and
the graph must be acyclic. Object order is immaterial. The graph describes the
conversation's possible continuations, not a classic token/parser program.

| Kind | Other fields | Meaning |
| --- | --- | --- |
| `response` | `advisor`, `opinion`, `caption`, `whenIncluded`, `whenSkipped` | Opinion is null (any) or a named result for that advisor. Caption is string or null (suppressed); optional clip. |
| `chance` | `probability`, `onSuccess`, `onFailure` | Exact rational probability `{numerator,denominator}`, between zero and one, representable in tenths for this profile. |
| `end` | None | Successful end of the conversation. |

Emit the opening, and initially mark no responding advisors as heard: the opening
speaker may respond once later. At a response, skip it if that advisor has already
responded or its nonnull opinion differs from the live P09 result. Follow
whenSkipped. Otherwise emit the response, mark that advisor heard and follow
whenIncluded. After three total chapters (opening plus two responses), finish
successfully without visiting another step. A null caption still counts as an
included response. End also finishes successfully, even with no responses.

A chance step selects success with its authored probability and follows the
corresponding edge. It does not change a hidden acceptance flag. F01 owns the
random policy; Appendix C specifies the exact ten-outcome selection and classic
conversion, including zero/one probabilities. Different response outcomes can
lead to distinct copies of a chance step when their later continuations differ.
A converter must preserve those continuations rather than introduce a global
`accepted` variable into the native format.

Optional clip is `{resource,startFrame,endFrame}`, referencing a declared video
resource and integer media coordinates. Preserve imported ranges, including a
reversed range; unsupported playback uses an explicit media admission policy.
Skipping video still presents meaningful captions and preserves P09/P10 effects.
Anarchy is `{caption}` with string or null and optional clip; P09's anarchy gate
selects it instead of ordinary council dialogue. These media choices do not
change opinion calculations, seen-advisor rules or the response limit.

## 7. Encyclopedia

`openciv2-encyclopedia/1` contains `locale`, `scenarioPolicies` and `topics`.
A topic has `{id,kind,subject,title,body,links}`. `kind` is `advance`, `improvement`, `wonder`,
`unit`, `terrain`, `government` or `concept`; `subject` is the corresponding rule
ID, or null for a concept. Title is a literal string; body is a literal string
or null for an unavailable rule description. Concept bodies must be strings.
A complete native catalog supplies each list-eligible rule identity exactly once,
including body=null where no description is available; absence of prose does
not remove a rule from its eligible list or suppress its computed facts. `links`
is an ordered array of topic IDs. Reject duplicate IDs or kind/subject pairs
(except null concept subjects) and dangling links, but allow link cycles.

`scenarioPolicies` is an array of `{scenario,descriptionsAvailable,showStandardAdvanceFacts}`.
Scenario references a manifest ID, unique within this catalog; the other fields
are booleans. Omitted scenario policies default to true/true. They describe the
information offered when a separate scenario resource context is active. The first follows P08's per-operation Scenario/directory gates;
false disables/skips description content at those gates. The second controls the
twelve fixed advance facts, but does not suppress expiration facts or query effects.
A base native catalog ordinarily has an empty policy array. These are not
permissions to reveal hidden state or bypass P08's eligibility. Appendix A maps the old DESCRIBE/
PEDIA presence tests and verifies policy agreement when converting a scenario.

P08 supplies topic eligibility, prerequisite relationships, knowledge visibility
and current rule facts. Display sorting, navigation/history and tree layout are
frontend choices; topic IDs remain stable through them. Prose cannot override those facts
or reveal hidden state. A topic's rule identity is separate from its name;
translations do not renumber rule entries. Native text can describe mechanics
without copying stock prose. Classic `DESCRIBE` indices/concepts map to these
topics. `PEDIA` prompt templates and fact text map to §6 messages and named
facts; their eligibility and assembly remain P08. Both inputs retain their
adapter and resource-fallback behavior. The native topic model preserves the
selected semantic content, including explicit links, without requiring classic
section numbers or a native control layout.

## 8. Scenario events

`openciv2-events/1` contains `events`, an ordered array of
`{id,trigger,once,actions}`. IDs are unique. `once` is boolean. Definitions
contain no Consumed state, wildcard bindings, RNG state or runtime cursor;
those belong to F02/F06 and must survive load/resume by the normal owner rules.
Installing fresh native definitions starts from S02's zeroed event defaults,
sets only the declared trigger/actions and JustOnce, and leaves Consumed clear.
Where S02 stores display-name payloads, populate them from the selected rule/world
names at installation; symbolic selectors use the corresponding S02 spelling.
Do not populate name fields the owning parser deliberately leaves absent, or
refresh stored names on every subsequent match. Unused text/location slots
remain absent/zero as in a fresh record. An ordinary base pack uses an empty array.

Each trigger has a `type` and the following fields. Unit/advance references here
are rule IDs resolved to their fixed indices; no filename/name search is added.
The five registered canonical government-advance IDs described in
[gameplay/governments](gameplay-format.md) resolve to their fixed classic slots
even when installed rules have custom IDs or no native IDs. An installed claim
at another slot is an error. Other references require one installed definition.
For hybrid classic rules without native unit IDs, a unit reference may instead
use an explicit `ruleSlots.units` mapping in the selected compatibility descriptor.
Validate that descriptor and its complete native rule catalog before resolving the
ID; the mapped installed slot must exist and have no different native ID. This
binds identity only: installed classic gameplay operands and display names remain
the event's inputs. Neither JSON order nor matching display names assigns a slot.
The selected rules and descriptor are retained by the content archive for restore.
Missing/ambiguous mappings and conflicting installed identities reject admission.

| Type | Other fields |
| --- | --- |
| `unitKilled` | `unit`, `attacker`, `defender` |
| `cityTaken` | `cityName` (literal matching name), `attacker`, `defender` |
| `turn` | `turn`: nonnegative integer or `every` |
| `turnInterval` | `interval`: nonnegative integer, including S02's zero behavior |
| `randomTurn` | `denominator`: integer 1…1000 |
| `negotiation` | `talker`, `talkerType`, `listener`, `listenerType`; classes `human`, `computer`, `either` |
| `scenarioLoaded` | None |
| `noSchism` | `defender` |
| `receivedTechnology` | `receiver`, `technology` |

Civilization selectors are `{"civilizationSlot":0…7}` or `{"special":"anybody"}`,
`{"special":"trigger-attacker"}`, `{"special":"trigger-defender"}`. These denote
world civilizations or trigger roles, not tribe-definition indices. Appendix B
records their classic sentinel mapping.
Negotiation definitions initialize S02's permission to Deny; NoSchism retains
its veto behavior. No new permission switch is implied by the JSON syntax.
Trigger-receiver uses the same Whom binding as trigger-defender. Only use a
selector where S02's resolver admits it; do not give Anybody or indirect values
new wildcard/recursive meaning in consumers. `unitKilled.unit` is a definite
unit ID. Action unit selectors additionally accept `{"special":"any-unit"}`
where S02 permits that code; their execution still follows its supported domain.

`actions` is an object. Omitted keys disable an action. Each present key occurs
once and has its complete payload; parsing it cannot depend on another action's
partial fields. The allowed keys and payloads are:

| Key | Payload |
| --- | --- |
| `playSound` | `{sound}`: a declared audio resource ID |
| `playMusic` | `{track}`: positive logical music-track identity; no CD device is required. Media service owns unavailable/skip behavior |
| `createUnit` | `{unit,owner,veteran,homeCityName,locations}`; veteran boolean, homeCityName literal name, 1…10 coordinate pairs in preference order |
| `moveUnit` | `{unit,owner,rectangle,destination,quantity}`; quantity nonnegative integer or `all` |
| `changeTerrain` | `{terrain,rectangle}`; terrain references a base terrain |
| `makeAggression` | `{who,whom}` |
| `changeTreasury` | `{receiver,amount}`; signed amount |
| `destroyCivilization` | `{whom}` |
| `grantTechnology` | `{receiver,technology}` |
| `showText` | `{lines}`: up to 20 literal strings, preserving empty strings |
| `suppressWonderMovies` | `true` |

Coordinates are integer `[x,y]` pairs in W01's doubled coordinates. Rectangle
is exactly four pairs in S02's original corner order; do not sort corners or
substitute screen coordinates. Home-city names and city-trigger names retain
S02 matching and special-name behavior. Decode definitions into its logical
records; classic event text still uses S02's original grammar/name resolver and
may have different accepted off-nominal parsing behavior.

Execute enabled actions in the table order above, as specified by S02 §8,
regardless of JSON key order. Retain live flags/parameters, failed-child behavior,
reentry and **late** Consumed publication. The `once` flag is not an early
reservation. Imported saves restore event runtime state; they do not blindly
reinstall these fresh definitions. No Lua runtime is required for either format.

## 9. Source selection, conversion and interoperability

The session explicitly selects a native pack or classic content roots. Optional
hybrid selection may use classic rules with native stock UI, for example, but
it must identify the source of each component in the resolved content record.
When a hybrid selection combines classic and native content, record selection
per semantic service (e.g. Civilopedia facts versus dialog messages). Its
compatibility resolver still tracks each underlying classic source and presence
separately. A catalog-wide override flag cannot model a scenario PEDIA override.
Reject an ambiguous selection; derive native scenario policy from the selected
sources when converting, and let classic-selected operations keep their original
presence/fallback behavior.
Do not detect a nearby original installation automatically. A classic scenario's
supplied rules/text/media retain their specified override precedence; selecting
new stock UI is not permission to discard that authored content. Missing or
invalid selected resources produce owner-appropriate diagnostics/fallbacks,
not silent substitution of a different ruleset.

`oc2 content resolve` inspects the selected pack chain, files and gameplay operands;
`oc2 content validate-rules` additionally admits the selected native rule definitions
and government advance bindings.
`oc2 content validate-encyclopedia` also validates the selected locale's §7
catalog against installed rules, requiring complete eligible subject coverage
and resolving topic links and scenario policies. Its report includes the selected
source receipt and topic/eligible/unavailable-description counts. It does not
validate other locales, PEDIA fact text, observer knowledge or desktop navigation.
`oc2 content validate-council` additionally admits the selected locale's §6.5
catalog: all three eras and 34 opinions per era, reachable acyclic continuations,
exact tenths probabilities and declared video references. Its report includes
source receipt and era/opinion/step counts. It does not decode media, convert
classic chapters or exercise live opinions and desktop council composition.
`oc2 content convert-council EARLY_SOURCE MIDDLE_SOURCE LATE_SOURCE CONTENT_MANIFEST NEW_OUTPUT VIDEO_EARLY VIDEO_MIDDLE VIDEO_LATE`
converts explicitly supplied P09 files into a complete native council component,
using declared video IDs. Optional `--parent` and `--locale` select dependencies
and output language. The JSON receipt records all source and video dependency
hashes. It requires a new destination and publishes only after native admission;
original sources and the manifest stay unchanged. This conversion preserves
same-line `#`/R control flow, opinion/seen predicates, captions and frame ranges.
It rejects reachable unsuccessful/malformed paths under the documented safe
profile and preserves zero/one chance draws. No ANARCHY text lookup is invented;
its output caption is null, and optional anarchy media remains an author choice.
These commands do not install a session;
complete pack validation and explicit import/export of supported classic resources
remain implementation work. Conversion reads user-selected input and writes
only a separate requested destination. Retain source hashes, selected language,
source kind, adapter version and unsupported/lossy fields in a receipt. The
receipt is local metadata outside classic saves/wire payloads. Do not include
absolute machine paths in distributable pack manifests. Retaining original
source bytes for lossless re-export is an optional local facility; a standalone
pack cannot depend on those bytes being present.

Classic saves/maps/scenarios, editor exports and N01–N05 messages retain their
existing formats and identities. Native content IDs/revisions/hashes do not go
into reserved bytes or become a required peer negotiation. An original peer
cannot apply changed built-in gameplay values; the [gameplay compatibility gate](gameplay-format.md#8-runtime-and-compatibility-work-still-required)
requires the classic baseline for original-peer play. An original peer
cannot read these JSON files: export applicable rules/scenario resources through
the classic codecs and provide equivalent content through the original workflow.
Validate representability and content selection, not merely that both sides use
the same nominal pack title. Unrepresentable content must fail an explicit
classic export/interoperability request rather than be silently approximated.

New-engine checkpoints may bind the selected content hashes outside classic
payloads. A supported original save still loads through explicit content selection
without requiring that sidecar. Do not change imported map seeds, scenario event
continuation or operation authority to accommodate the new content format.

## 10. Validation and delivery

The [format examples](examples/README.md) illustrate individual documents and
records, including every runtime text form. They are deliberately incomplete as
a playable pack. The [schemas and developer checker](schemas/README.md) validate
structure and documented field constraints, including the expected rejection of
the rules and council fragments. They do not resolve a selected pack, validate
semantic references or establish runtime acceptance. The schema guide lists the
additional checks that remain required.

M1's exact validation and three classic-to-native conversion deliverables are
enumerated in [M1-02](../m1-closeout.md#m1-02-content-and-conversion-matrix).
The existing manifest/resolver, rules/names/preferences and classic adapters are
regression coverage. This full-format document does not enlarge M1 to every
component, reverse converter or playable-pack check below. M2/M5 adds the
registered semantic messages/help/facts/advice, menus, documents, conditional
council dialogue, encyclopedia and scenario authoring paths.
Before claiming a standalone playable release, supply the complete base pack,
required interaction registry and provenance, and pass these checks:

1. Start a fresh game with access only to native content; no original executable,
   installation, text files or hidden fallback directories.
2. Feed equivalent authored JSON/classic fixtures through their adapters and
   compare logical tables, city-name sequences, preferences and conditional
   gameplay effects under X02. Include disabled advances, scaled movement/HP,
   cost/AI conversions, duplicate names/preferences and retained reload fields.
3. Exercise classic missing-section/fallback, supported custom values, partial
   failure and live publication; do not use native prevalidation to erase those
   compatibility requirements. Native failures leave a pre-install session intact.
4. Verify every required runtime row of the [text inventory](text-resources.md):
   text/input parameters, choice identity/results, named help/facts, dynamic advice
   lookup, menu actions, five-component locale selection, scenario/alternative
   briefings, explicit scenario DESCRIBE/PEDIA presence gates, all credits modes
   and council branches. Include imported rejected-response/greater-R and `#`
   continuations, initial-speaker repetition, opinion mismatch and three-chapter
   termination; the native dialogue must express the same branches without a
   parser-acceptance variable.
   Cover classic overrides, city-name event matching, fixed event action order
   and save/resume state. Documentation-only files must never supply runtime rules.
5. Reject unknown versions/fields, duplicate IDs/keys, missing slots/references,
   malformed numeric data, path escapes, hash mismatches and unsupported classic
   conversions. A file-format error must identify component, record and field.
6. Run bidirectional original-file exchanges and mixed original-peer sessions
   with equivalent selected content; JSON-only self-round-trips do not establish
   original interoperability. Keep AI/map-generation acceptance unchanged.

## Appendix A. Classic compatibility descriptor

This appendix is the compatibility boundary, not the standalone content model.
Format `openciv2-classic-compatibility/1` contains `profile`, `encoding`,
`ruleSlots`, `textLookups`, `scenarioFiles`, `scenarioResources` and
`retainedUnitFlags`, plus `format` and optional metadata-only `extensions`.
Profile must match the manifest. Encoding is `windows-1252` for version 1.
When no descriptor is supplied, use the registered profile's mappings and codec;
if a required identity remains unresolved, fail validation. Never assign slots
from JSON order or localized names. Original file payloads are not dependencies
of this descriptor. The format/profile registries are implementation work.

- `ruleSlots` maps each native rule-collection name to an array of `{id,slot}`.
  Each ID must be defined in the selected rules; slots have the domains in
  Appendix B. These supplement profile mappings for custom IDs. After resolution,
  each required slot has exactly one definition and each definition one slot.
  An explicit mapping cannot relocate an already registered canonical identity.
  The descriptor is replaced as a whole by a manifest overlay, not deep-merged.
- `textLookups` maps locale to arrays of `{source,target}`. Source is
  `{resource,section}` with optional nonnegative `index`; resource is an uppercase
  extensionless stem matching `[A-Z][A-Z0-9_-]*`, and section is the exact F03
  lookup argument **before** it prepends `@`. Target is `{kind,id}`, with kind
  `label`, `message`, `help` or `fact`, resolving in that locale's native catalog.
  Index addresses an owner-defined logical item, not a byte offset: label indices
  exclude the leading count, POPUPS indices 0/1/2 are OK/Help/Cancel, and HELP/fact
  rows follow the consumer's specified sequence. Duplicate source addresses
  under the classic comparison are errors; absent index differs from index 0.
  Multiple addresses may share one target. These mappings register no commands.
- `scenarioFiles` is an array of `{file,scenario}`. File is a basename including
  its world-file extension; scenario references a manifest ID. Names are unique
  under classic filename comparison **within the selected scenario context**.
  Associate the final F06-selected alternative, not the initial request. This
  is an adapter for identity-less original worlds, not native briefing lookup.
- `scenarioResources` contains `{scenario,locale,presentResources}` records,
  unique by scenario/locale, recording which uppercase resource stems exist in
  that selected scenario scope, even when empty. This is conversion/export
  metadata; it does not set the world's Scenario flag or create files at runtime.
  Verify agreement with the native encyclopedia's policy: DESCRIBE presence maps
  to descriptionsAvailable, and PEDIA presence maps to the negation of
  showStandardAdvanceFacts. P08 still owns each operation's directory/Scenario
  gate and the fact reads/effects that remain when display is suppressed.
- `retainedUnitFlags` contains `{unit,positions}` records for otherwise unnamed
  classic data. Unit resolves to a rule ID; positions is a duplicate-free array
  containing only 15 in this version. Publish/serialize that retained value
  without inventing a new capability. Named abilities remain in native rules.

When converting indexed text, decode its consumer-specific markers first. For
example PEDIAUNITFACTS discards its first character; native fact bodies contain
the resulting authored prose, and a classic exporter restores a suitable marker.
Preserve P08's special expiration-prefix and ordered assembly behavior at the
corresponding semantic boundaries; never apply those source transforms twice.

The registered semantic request determines parameter types, composition, input
publication and classic result mapping. A native view asks for its semantic
message/help/fact; it never needs a source address. The classic adapter translates
that request to the selected text resource and executes F03/P04 at its required
boundaries. Conversion maps live STRING/NUMBER/HEX slots to typed semantic
parameters/formatters; it must not freeze their current values into strings.
Retained source bytes and unknown constructs belong in a separate import receipt
or an explicitly retained classic source, not an opaque required native blob.

Production advice has a direct conversion: MILITARY/DOMESTIC become headings;
name-keyed `@@<production name>` bodies become recommendations; `@@WONDER` and
`@@DEFAULT` become the wonder/default messages. Those are F03 lookup arguments
`@<name>`, `@WONDER`, `@DEFAULT`. The selected native productionName retains the
stored key spelling needed by live matching. Diagnose collisions with reserved
classic keys on export. The native author supplies no leading `@`.

MENU group titles and rows map to P05's fixed actions. Separators consume no row;
shortcut hints/mnemonics are optional presentation and do not register handlers.
MAPMENU has a separate companion-tool action registry. Credits mode 0/1/2/3 maps
to CREDITS/MPCREDITS/FCREDITS/SCREDITS, section CREDITS, and native credit IDs
base/multiplayer/fantastic-worlds/scenarios. A leading `^` selects a heading;
other line text, blank lines, completion and caller close remain intact.

S01 still derives a classic SCENARIO resource by changing the final world's
extension to the selected language extension. A converter associates its content
with a scenario ID via scenarioFiles; a missing associated resource uses S01's
generic branch. A native external-world declaration can describe a briefing
without asserting that a matching world has been bundled.

Classic file/existence selection and label-tail fallback remain input meanings.
Retained native streams and partial parser publication are reference machinery;
prevalidation may stage a complete decoded resource under X01. Where a classic resource cannot be expressed under
the native admission contract, report the specific gap and retain the original
selection or reject conversion; do not silently repair it.

## Appendix B. Classic rule and name conversions

This profile fixes the following external identities. Internal representation
is free; these mappings are needed for classic rules, file/wire interchange and
behaviorally significant fixed-identity rules, scans and ties.

| Native collection | Classic slots |
| --- | --- |
| advances | 0…99 |
| improvements | 0…66: None 0, buildings 1…34, spaceship parts 35…37, Capitalization 38, wonders 39…66 |
| units | 0…61 |
| terrain | 0…32, base terrain 0…10 |
| governments | 0…6, F03 order |
| tribes | 0…20 in RULES/LEADERS; distinct from world civilization slots |
| commodities | 0…15 |
| orders | 1…12 |
| difficulties | 0…5 |
| diplomaticAttitudes | 0…8 |

`globalRules` corresponds to F03's COSMIC parameters by **name**, using the
existing 22-value mapping; JSON member order is immaterial. Tribe leader names,
preferred gender/color/style, plural name, adjective, three personality traits
and government title overrides map to F03's fields without changing defaults,
clamps, retained-name policies or cursor lifetimes. Duplicate title overrides
keep their last-wins behavior. New field names do not change those AI parameters.

Normalize native units explicitly: whole movement points undergo the existing
road-multiplier conversion once. For hitPoints H, the nominal classic authoring
value is H/10; F03's HP conversion publishes H. Do not feed H itself to a reader
that multiplies by ten. Thus JSON HP 30 and classic HP token 3 agree. A classic
wrapped result not representable in the stated native domain cannot be silently
rounded to a multiple of ten; reject conversion or keep the classic source.
For defenseMultiplier n/d, the corresponding F03 input is exactly 2*n/d, not a
floating approximation. A unit's row cost remains a row cost; no tenfold shield
conversion is implicit in JSON. Other fields retain F03's documented conversions,
reference fixup and enabled-before-fixup behavior exactly once.

Domain, role, epoch and category names map to their zero-based codes in the
order listed in §4; preferred leader gender maps male/female to 0/1.
The fifteen named unit abilities in §4 map to F03 positions 0…14 in their listed
order; position 15 is retained separately as Appendix A specifies. Conditions
None/Never, signed consumer views and wonder obsolescence stay distinct.

C01 resolves civilizations.pluralName with the same comparison as a CITY section
name and cityNames in list order. The compatibility result for a cursor wrapping
255→0 is `@` followed by that **stored matching pluralName**, then the ordinary
publication truncation, because the original publishes its just-found header.
Calculate that result directly; no virtual stream is needed.
Missing versus exhausted lists, retries, cursor effects and failure outcomes
still follow C01. Classic @STOP and F03 line trimming/254-byte reads are input
syntax/admission details. Native city-name strings must be nonempty single lines
representable under this profile; preserve the existing 254-byte authoring limit
and reject values that would become empty or an @STOP terminator on classic
export. Never introduce uniqueness filtering or change CityTaken name matching.

`humanCityDefensePriority: deprioritize` sets F03's NoDefend state; unchanged
retains it, including when a classic NODEFEND section is absent. Build preferences
map to AUTOBUILD's ordered improvement identities 1…38, keeping duplicates,
first-name-match compatibility and the 32-entry limit. These are updates, not a
new snapshot format with implicit reset-to-false behavior.

Native event action names map to S02 in its fixed execution order:
playSound→PlayWaveFile, playMusic→PlayCDTrack, createUnit→CreateUnit,
moveUnit→MoveUnit, changeTerrain→ChangeTerrain, makeAggression→MakeAggression,
changeTreasury→ChangeMoney, destroyCivilization→DestroyACivilization,
grantTechnology→GiveTechnology, showText→Text,
suppressWonderMovies→DontPlayWonders. Sound resource IDs resolve to declared
paths at the boundary. A music track is a logical media selection; original
export uses its track number, but the new engine need not own a CD device.
Once maps to JustOnce; it does not move S02's late Consumed publication.
CivilizationSlot is the logical world identity, not a tribe index or byte offset.
Anybody/trigger-attacker/trigger-defender map to S02 codes −2/−3/−4; direct
identities remain 0…7 and retain each consumer's admission/resolution rules.

## Appendix C. Council result and control-flow mapping

Era IDs early/middle/late map to P09's existing variants 0/1/2. The following
opinion IDs name P09's existing results; their conditions and priority remain
entirely in P09. Science result 6 is reserved by the ordinary chooser but remains
addressable for supplied content/cheat preview. An ID is not a new predicate.

| Advisor | Opinion IDs in classic result order, starting at 1 |
| --- | --- |
| military | unit-shortage, land-capability-lag, naval-capability-lag, no-barracks, undefended-capital, ready, peaceful-power |
| science | science-lag, low-science-rate, research-building-shortage, trade-shortage, competitive-research, reserved, science-lead |
| economic | treasury-deficit, economic-technology-needed, economic-building-shortage, trade-technology-needed, trade-capacity-shortage, low-surplus, healthy-surplus |
| foreign | no-contact, alliance-opportunity, diplomatic-technology-needed, poor-relations, intelligence-needed, seek-exchanges, relations-established |
| domestic | democratic-disorder, luxury-spending-needed, unhappiness, balanced-without-luxuries, content, celebrating |

The native graph has no retained `accepted` flag. To convert P09's classic
chapter grammar, track parser continuation and acceptance **during conversion**.
Emit response edges for acceptance/rejection and resolve each later `#` against
that path's acceptance. Duplicate a continuation when its outcomes differ by
incoming acceptance. A greater R branch leaves acceptance unchanged; the other
branch clears it. A later accepted-guard can therefore terminate even after a
successful random gate. Do not turn R into unconditional acceptance.

For native probability n/d, require exact k=10*n/d in 0…10. Use the F01 inclusive
1…10 choice and select success when draw>10−k. A classic R threshold t converts
to k=clamp(10−t,0,10), evaluated mathematically without an incidental conversion
overflow. Preserve decision identity, dependencies and live opinion tests. Chance
steps explicitly select even when probability is 0 or 1; X01's equivalence rule
still governs any implementation optimization. Greater/equal boundary behavior
and conditional reuse must not change accidentally.

Classic response-category tests become the native advisor/opinion tests; its
seen-category set becomes the heard-response set, excluding the initial speaker.
A selected chapter and a skipped caption are different: later `*` captions become
null while still counting as a chapter. A leading `*` on the initial caption is
literal. `;` and end resolve to next-line continuation and end; same-line `#`/R
continuations become explicit edges. Reject unrepresentable malformed retained-
category cases under the declared safe profile rather than inventing a category.
Native graph object order is immaterial, and no parser cursor is runtime state.
P09 defines successful classic interpretation. EOF or failed decoding may reject
an unpublished resource safely without publishing the original partial parser.

#### Audience, conversation and gifts

V05 uses selected `audience.*` fragments for emissary reception, audience demands,
the conversation menu and notices, and all gift selectors/notices. These are
noninteractive text fragments. Core and Session retain the numeric reply values,
available choices, private recipient, disclosure gates and continuation state.
Only the following text parameters may be declared for each suffix:

| Suffix | Permitted text parameters |
| --- | --- |
| `end` | none |
| `propose-alliance` | none |
| `propose-peace` | none |
| `request-aid` | none |
| `demand-tribute` | none |
| `demand-withdrawal` | none |
| `cancel-alliance` | none |
| `request-favor` | none |
| `offer-gift` | none |
| `conversation` | `name` |
| `join-war` | `name`, `target` |
| `tribute` | `number`, `name` |
| `give-technology` | `advance`, `name` |
| `over-abarrel` | `name`, `advance` |
| `decline` | none |
| `accept` | none |
| `cancel` | none |
| `technology` | none |
| `gold` | none |
| `military-unit` | none |
| `gift-technology` | none |
| `gift-gold` | none |
| `gift-city` | none |
| `gift-unit` | none |
| `gift` | `name` |
| `gold-amount` | `number` |
| `receive` | none |
| `refuse` | none |
| `intelligence` | none |
| `receive-prompt` | `title`, `leader`, `name` |
| `notice-continue-un` | `wonder`, `name` |
| `notice-continue-hawks` | `name` |
| `notice-senate-cease` | `name` |
| `notice-wall-peace` | `name`, `wonder` |
| `notice-unpeace` | `name`, `wonder` |
| `notice-wall-cease` | `name`, `wonder` |
| `notice-uncease` | `name`, `wonder` |
| `notice-notorious-big` | `name`, `target` |
| `notice-notorious-hate` | `name`, `target` |
| `notice-attitude-ally` | `name` |
| `notice-attitude-peace` | `name` |
| `notice-attitude` | `name` |
| `notice-welcome-ally` | `name` |
| `notice-welcome-peace` | `name` |
| `notice-welcome` | `name` |
| `notice-doody-ally` | `name` |
| `notice-doody` | `name` |
| `notice-please-city` | `name`, `city` |
| `notice-ally-plea` | `name` |
| `notice-ally-brag` | `name` |
| `notice-patience-ally` | `name` |
| `notice-cease-expire` | `name` |
| `notice-ambassadors` | `name`, `unit` |
| `attitude` | `attitude` |
| `gift-notice-know-no` | `name` |
| `gift-notice-wasting` | `name` |
| `gift-notice-accept` | `name` |
| `gift-notice-military-none` | `name` |
| `gift-notice-military-no` | `name` |
| `gift-notice-breakthrough` | `name`, `advance` |
| `audience-outa-here` | `name` |
| `audience-begone` | `name` |
| `audience-provoke` | `name` |
| `audience-accursed-wall` | `name`, `wonder` |
| `audience-accursed-un` | `name`, `wonder` |
| `leader` | `title`, `leader`, `name` |
| `forced-reception` | `leader` |
| `greeting` | `leader`, `name`, `attitude` |
| `vendetta` | none |
| `nuclear-weapons` | none |
| `your-nuclear-weapons` | `leader` |
| `both-nuclear-weapons` | none |

`name` is the civilization named by the selected semantic notice/decision;
`target` is its third party. `advance`, `city`, `unit`, `wonder`, `title`, `leader`
and `attitude` are installed names or captured presentation values. `number` is
invariant decimal text for the actual Core offer or amount. Technology/city/unit
option identities and names remain those of the prepared selector; native text
cannot create extra options. Cancel retains 0 for menu/technology/gold and −1 for
city/unit, and conversation actions retain 0–8 with only Core's available subset.

The emissary `leader` fragment composes title/leader/civilization for notice
operands. Greeting appends `vendetta` and `nuclear-weapons` only when admitted;
`both-nuclear-weapons` is used only for variant 2 of the nuclear acknowledgement.
Conversation greeting/displeasure notices append `attitude` using the current
Core attitude category and installed name. These appended fragments supply their
own separators. Identical stock branches share their listed fragment (for
example Welcome/Howdy and PleaseCity/PleaseCities). Schism retains the existing
tutorial profile. Each fragment and composed notice is bounded to 65,536 UTF-16
code units. Literal percent/caret text is not parsed as classic substitutions.

Only selected content is interpreted. Missing/invalid reached content fails
without a native-to-stock fallback. Earlier charges, gifts or other committed
effects survive presentation failure. Prepared text, options and delivered
notices survive the existing owner checkpoints; neither repaint nor restoration
re-renders accepted effects. Ordinary/classic owners retain existing prose.

This is not a complete V05 catalog: opening treaties, technology bargaining,
favors, demands, ally requests and general war/contact announcements remain
separate consumers, now bound through the [diplomacy profile](#remaining-local-diplomacy).
The native end-to-end qualification here is P07 Contact →
allied conversation → Offer gift → Gold → return/end audience. No Core algorithm,
wire format, or supported pending-operation set changes with this profile.

#### Remaining local diplomacy

The `diplomacy.*` profile completes selected native text bindings for the existing
local V04/V05 Session consumers alongside `audience.*` and P07 `foreign-report.*`.
It covers attack permission, opening treaties, treaty concessions, technology
sale/exchange/captured choices, favors, ally requests, border warnings and general
war/contact/treaty announcements. Research/government children retain their own
profiles. These are text fragments, not executable choices or event definitions.
Only the following text parameters may be declared for each suffix:

| Suffix | Permitted text parameters |
| --- | --- |
| `research-goal` | none |
| `receive-technology` | none |
| `decline` | none |
| `buy-technology` | none |
| `technology-sale` | `advance`, `name`, `number` |
| `offer-technology` | `advance` |
| `technology-exchange` | `name`, `advance` |
| `opening-alliance` | `name` |
| `opening-solidarity` | `target` |
| `opening-grant-cease` | `name` |
| `opening-peace` | `name` |
| `opening-technology` | `advance`, `name` |
| `opening-gold` | `number`, `name` |
| `opening-gold-for-peace` | `number`, `name` |
| `opening-grovel` | `name` |
| `accept` | none |
| `treaty-technology` | `advance`, `name`, `treaty` |
| `treaty-gold` | `name`, `number`, `treaty` |
| `treaty-solidarity` | `name`, `target` |
| `leave` | none |
| `exchange-technology` | none |
| `join-war` | none |
| `exchange-maps` | none |
| `back` | none |
| `oppose` | none |
| `favor` | `name` |
| `war-payment` | `name`, `price`, `target` |
| `gold-price` | `number` |
| `technology-price` | `advance`, `second` |
| `ally-bonus` | `number` |
| `ally-request` | `name`, `target`, `payment` |
| `declare-war` | none |
| `other-cities` | `city` |
| `withdraw-demand` | `name`, `city` |
| `border-warning` | `name`, `city` |
| `ends-alliance` | `target` |
| `war-alliance` | `name`, `target`, `payment`, `alliance` |
| `war-payment-technology` | `number`, `advance` |
| `war-payment-gold` | `number` |
| `withdraw` | none |
| `fight` | none |
| `continue` | none |
| `ally-declare-war` | none |
| `break-peace` | none |
| `break-tribute` | none |
| `break-ceasefire` | none |
| `anger` | none |
| `cancel` | none |
| `proceed` | none |
| `attack` | `name`, `consequence` |
| `technology-notice-refused-medium` | `name` |
| `technology-notice-refused-mad` | `name` |
| `technology-notice-wonder-blocked` | `name`, `wonder` |
| `technology-notice-not-now` | `name` |
| `technology-notice-unavailable` | `name` |
| `technology-notice-gift` | `name`, `advance` |
| `technology-notice-petty` | `name` |
| `treaty-notice-no-small` | `name`, `treaty` |
| `treaty-notice-no-thanks` | `name`, `treaty` |
| `treaty-notice-no-patience` | `name`, `treaty` |
| `treaty-notice-no-dislike` | `name`, `treaty` |
| `treaty-notice-no-winning` | `name`, `treaty` |
| `treaty-notice-no-betray-weak` | `name`, `treaty` |
| `treaty-notice-thanks-anyway` | `name`, `treaty` |
| `treaty-notice-goodbye` | `name` |
| `favor-notice-map-no` | `name` |
| `favor-notice-no-contact` | `name`, `target` |
| `favor-notice-at-war` | `name`, `target` |
| `favor-notice-refused-war` | `name`, `target` |
| `favor-notice-eternal-allies` | `name`, `target` |
| `favor-notice-unaffordable` | `name` |
| `favor-notice-declare` | `name`, `target` |
| `favor-notice-betray-ally` | `name`, `target` |
| `favor-notice-betray-peace` | `name`, `target` |
| `demand-notice-provoke` | `other` |
| `demand-notice-apologize` | `other` |
| `demand-notice-no-violators` | `other` |
| `demand-notice-feeble` | `other` |
| `demand-notice-sympathy` | `other` |
| `demand-notice-feeble-ally` | `other` |
| `demand-notice-taunt-ally` | `other` |
| `demand-notice-give-gold` | `other`, `number` |
| `demand-notice-give-technology` | `other`, `advance` |
| `opening-notice-did-not-prove` | `name` |
| `opening-notice-continue-un` | `wonder`, `name` |
| `opening-notice-continue-hawks` | `name` |
| `opening-notice-overrule-cease` | `name` |
| `opening-notice-wall-over-cease` | `name`, `wonder` |
| `opening-notice-un-over-cease` | `name`, `wonder` |
| `opening-notice-continue-war` | `name` |
| `opening-notice-worthless` | `name` |
| `opening-notice-overrule-peace` | `name` |
| `opening-notice-wall-over-peace` | `name`, `wonder` |
| `opening-notice-un-over-peace` | `name`, `wonder` |
| `opening-notice-no-peace` | `name` |
| `contact-city` | `city` |
| `contact-sign-alliance` | `name`, `other`, `target` |
| `war-notice-alliance-cancelled` | `name`, `other` |
| `war-notice-ally-helps` | `target`, `name`, `other` |
| `war-notice-ally-activated` | `name`, `target`, `other` |
| `war-notice-joined-war` | `name`, `target`, `other` |
| `attack-notice-allied` | `name` |
| `attack-notice-overruled` | `government`, `name` |
| `attack-notice-united-nations` | `name`, `wonder` |
| `attack-notice-hawks` | `name` |
| `attack-notice-aggressor` | `name` |
| `contact-notice-un-force` | `name`, `other`, `wonder` |
| `contact-notice-wall-force` | `name`, `other`, `wonder` |
| `contact-notice-ally-makes-peace` | `name`, `other` |
| `contact-notice-sign-peace` | `name`, `other` |
| `contact-notice-cancel-allied` | `name`, `other` |
| `contact-notice-ally-makes-war` | `name`, `other` |
| `contact-notice-declare-war` | `name`, `other` |
| `contact-notice-cancel-peace` | `name`, `other` |
| `treaty-alliance` | none |
| `treaty-peace` | none |
| `treaty-ceasefire` | none |
| `treaty-agreed` | `name`, `other`, `treaty` |
| `did-not-help` | `name`, `target` |
| `alliance-cancelled` | `name` |
| `maps-accepted` | `name` |
| `technology-taken` | `name`, `advance` |
| `alliance` | none |
| `peace` | none |

`name`, `other` and `target` are the semantic participants supplied by the selected
notice/decision. `advance`, `second`, `city`, `wonder` and `government` are captured
or installed names. `number` is invariant decimal text for the actual offer or
notice, including signed values. `treaty` uses the native alliance/peace fragment
for a proposal, or the distinct negotiated treaty name for an agreement.
Technology-price composition preserves the first/second offered advance order.

`consequence`, `price`, `payment` and `alliance` are already formatted native
fragments selected by the owning branch. Optional payment, technology and city
suffixes are not read when absent; appended fragments supply their own separators.
The final composed message, as well as every fragment, is bounded to 65,536 UTF-16
code units. Unknown parameters, missing operands, interactive controls, duplicate
IDs, blank or oversized selected content fail explicitly. Unreached bodies are
not interpreted, and missing native content never silently substitutes stock prose.

Semantic reply values remain with Session/Core: opening alliance, ceasefire and
peace offers still accept 0 and decline 1, while concessions and ordinary treaty
bargaining retain their existing values. Captured technology still uses advance
identities, noncancellable selection and 100 for the research-goal child. Attack
permission still does not itself declare war. Native text cannot change admission,
choices, recipients, treaty effects, map disclosure, event order or random draws.

Private notices use their supplied recipient; unscoped war/contact announcements
use the existing viewer, independently of command initiator. Saved prepared
choices and delivered notices retain their text. Rendering and repaint do not
repeat effects. Required notice failures retain the exact completed prefix: map
acceptance is before disclosure, while a negotiated treaty notice is after the
agreement's world changes. The text binding changes no checkpoint formats or
supported pending-operation set. Ordinary/classic owners retain existing prose;
complete redistributable locale catalogs and classic section mapping are separate
acceptance work.


### Movement, trade, combat and capture

The `movement.*` profile binds the existing local U02/U04/U05/U06/U07, C07/C09
and W06 prompts and notices. Each selected fragment uses literal native runs and
only the text parameters listed below. Optional titles precede bodies with a
newline. Choices, inputs and non-null defaults are prohibited. Rendered text must
be nonblank and at most 65,536 UTF-16 characters, including composed village and
caravan text. A missing/invalid selected fragment fails explicitly; unused bodies
remain opaque, while duplicate message IDs always fail. Classic percent tokens
and carets remain literal. Numeric operands use invariant decimal formatting.

Core retains visibility, recipient selection, reply values, gameplay and effect
order. Installed advance names remain rule data. Captured and recaptured outcomes
have separate whole sentences; food/trade deliveries and paradrops with/without
a nearby city likewise select whole sentences. No optional branch requires its
fragment until selected. `argument0`–`argument3` are the already disclosed combat
opening operands, not additional world queries. `text` embeds a selected village
notice; `demand` is empty or a selected cargo-demand sentence.

| Message suffix after `movement.` | Allowed text parameters |
| --- | --- |
| `not-on-map` | None |
| `too-many-cities` | None |
| `allied-repair` | `unit`, `name` |
| `no-landfall` | `unit` |
| `cannot-occupy` | `unit` |
| `landing` | `name`, `city` |
| `sinking` | `name` |
| `fuel-loss` | `name` |
| `foreign-requires-amphibious` | `unit` |
| `foreign-noncombat-unit` | `unit` |
| `foreign-requires-fighter` | `unit` |
| `expulsion-cannot-expel` | `adjective`, `unit` |
| `expulsion-victim-returned` | `name`, `adjective`, `unit`, `city` |
| `expulsion-allied-return` | `adjective`, `unit`, `city` |
| `expulsion-expelled` | `adjective`, `unit`, `city` |
| `food-delivery` | `cargo`, `home`, `city` |
| `trade-delivery` | `cargo`, `home`, `city`, `number` |
| `reciprocal` | `adjective`, `home`, `cargo`, `city`, `return` |
| `donation` | `city`, `number`, `remaining` |
| `hut-scrolls` | `advance` |
| `hut-tribe` | None |
| `hut-mercenaries` | None |
| `hut-metals` | `number` |
| `hut-nothing` | None |
| `hut-barbarians` | None |
| `hut-nomads` | None |
| `village` | `x`, `y`, `text` |
| `landfall` | `unit` |
| `stay-aboard` | None |
| `disembark` | None |
| `stop-movement` | None |
| `continue` | None |
| `stop` | None |
| `deliver` | None |
| `help-wonder` | None |
| `demanded` | None |
| `not-demanded` | None |
| `caravan` | `cargo`, `city`, `demand` |
| `expel-prompt` | `adjective`, `unit` |
| `fatigue` | `number`, `remaining` |
| `expel` | None |
| `attack` | None |
| `cancel` | None |
| `palace` | `city`, `number` |
| `decline` | None |
| `move-palace` | None |
| `research-goal` | None |
| `captured-technology` | None |
| `paradrop-already-moved` | None |
| `paradrop-requires-city-or-airbase` | None |
| `paradrop-ocean` | None |
| `paradrop-foreign-unit` | None |
| `paradrop-range` | `number` |
| `nuclear-use-weapons` | `name` |
| `nuclear-intercepted` | `name` |
| `treaty-sneak-attack` | `winner` |
| `treaty-break-ceasefire` | `winner` |
| `combat-multiple-loss` | `number`, `winner`, `loser` |
| `combat-multiple-win` | `number`, `winner`, `loser` |
| `combat-ransom` | `number` |
| `combat-cancel-peace` | `winner`, `loser` |
| `combat-ally-under-attack` | `loser`, `winner` |
| `combat-ally-attacking` | `winner`, `loser` |
| `paradrop-city` | `adjective`, `unit`, `x`, `y`, `city` |
| `paradrop-destination` | `adjective`, `unit`, `x`, `y` |
| `partisans` | `adjective`, `city` |
| `promotion` | `name` |
| `recapture-capture` | `winner`, `city`, `loser`, `number` |
| `capture-capture` | `winner`, `city`, `loser`, `number` |
| `recapture-winner-ally` | `winner`, `city`, `loser` |
| `capture-winner-ally` | `winner`, `city`, `loser` |
| `recapture-general` | `winner`, `city`, `loser` |
| `capture-general` | `winner`, `city`, `loser` |
| `capture-incited` | `city`, `loser`, `winner` |
| `capture-palace-escape` | `loser`, `city`, `number` |
| `capture-abandoned-wonder` | `loser`, `wonder`, `city` |
| `capture-still-one-wonder` | `loser`, `wonder`, `city` |
| `capture-still-wonders` | `loser`, `wonder`, `number`, `city` |
| `capture-captured-wonder` | `wonder`, `city` |
| `capture-lost-wonder` | `wonder`, `city`, `winner` |
| `capture-loser-ally` | `loser`, `city`, `winner` |
| `opening-missile-attack` | `argument0` |
| `opening-pearl-harbor` | `argument0`, `argument1`, `argument2` |
| `opening-battery` | `argument1`, `argument2` |
| `opening-battery-with-sdi` | `argument1`, `argument3`, `argument2` |
| `opening-scramble` | `argument0`, `argument1`, `argument2` |
| `opening-amphibious-attack` | `argument1`, `argument2` |

Landfall retains 0 stay / 1 disembark. Long movement retains 0 continue / 1 stop.
Expulsion retains 0 expel / 1 attack / 2 cancel; fatigue retains 0 attack / 1
cancel. Caravan options retain the Core action values (0 continue, 1 deliver,
2 help wonder). Palace relocation retains 0 decline / 1 relocate. Captured
technology uses installed advance indices and 100 for the research goal. Existing
cancellation, timeout and noncancellable rules remain unchanged. This text
profile grants no additional pending-operation save support.

Standalone full locales and classic section/slot mappings remain separate work.

## Native unit actions and lifecycle text

The native owner binds `unit-action.*` to existing C01 founding, U04 disbanding,
U05 airlift, W04 terrain work, W06 ransom and U01/V06/V07 lifecycle consumers.
Selected fragments use the strict native fragment contract: text parameters only,
no choices, nonblank output and a 65,536-character composed limit. Missing or
malformed reached fragments fail explicitly, without built-in prose fallback.
Unreached optional branches need no fragment. Unicode, installed names and
classic-looking tokens remain literal. Numbers use invariant decimal text;
`year` is the existing founding notice year, not a new date-format decision.

| Suffix after `unit-action.` | Allowed text parameters |
| --- | --- |
| `airlift-ship` | None |
| `airlift-aircraft` | None |
| `airlift-no-airport` | None |
| `airlift-already-used` | `name` |
| `airlift-no-destinations` | None |
| `airlift-shot-down` | `name` |
| `airlift-arrived` | `name`, `destination` |
| `founding-requires-settler` | None |
| `founding-ocean` | None |
| `founding-adjacent-city` | None |
| `founding-population-limit` | `number` |
| `work-action-fortress` | None |
| `work-action-road` | None |
| `work-action-irrigate` | None |
| `work-action-mine` | None |
| `work-action-transform` | None |
| `work-action-clean` | None |
| `work-action-airbase` | None |
| `work-action-other` | None |
| `work-rejected` | `unit`, `action`, `reason` |
| `founded` | `city`, `year` |
| `first-production` | `city` |
| `barbarian-landing` | `city`, `x`, `y` |
| `name-city` | None |
| `found-city` | None |
| `city-name` | None |
| `disband-prompt` | `name` |
| `keep` | None |
| `disband` | None |
| `airlift-warning` | None |
| `cancel` | None |
| `airlift` | None |
| `airlift-destination` | None |
| `ransom` | `text`, `number`, `city` |
| `pay-ransom` | `number` |
| `refuse` | None |
| `creation-too-many-units` | None |
| `creation-ships` | None |
| `creation-aircraft` | None |
| `creation-caravan` | None |
| `creation-first-military` | None |
| `creation-second-military` | None |
| `spy-survived` | `unit` |
| `spy-veteran-survived` | `unit` |
| `spy-died` | `unit` |
| `spy-caught` | `unit` |
| `spy-destination` | `text`, `destination` |
| `civilization-destroyed` | `adjective`, `name` |
| `spaceship-returning` | `adjective` |
| `spaceship-destroyed` | `adjective` |
| `civil-war` | `adjective`, `other` |
| `incident-leniency` | `name`, `attitude` |
| `incident-terror` | `name` |
| `incident-war` | `name` |
| `incident-allied` | `name` |
| `incident-senate-scandal` | `name` |
| `requires-unit-role` | `name` |
| `configured-location` | None |
| `requires-building-advance` | `advance`, `name` |
| `building-advance-unavailable` | `name` |
| `rejection-requires-advance` | `name` |
| `rejection-already-building` | `name` |
| `rejection-excludes-building` | `name` |
| `rejection-excludes-wonder` | `name` |
| `rejection-excludes-wonder-exists` | `name` |
| `rejection-requires-building` | `name` |
| `rejection-requires-unit-type` | `name` |
| `rejection-requires-government` | `name` |
| `rejection-requires-location` | `name` |
| `rejection-requires-wonder` | `name` |
| `rejection-requires-wonder-exists` | `name` |
| `rejection-rule-hook` | `name` |
| `rejection-cannot-improve` | None |
| `rejection-already-airbase` | None |
| `rejection-already-fortress` | None |
| `rejection-already-railroad` | None |
| `rejection-already-mining` | None |
| `rejection-no-water` | None |
| `rejection-already-farmland` | None |
| `rejection-no-pollution` | None |
| `rule-unavailable` | None |
| `role-attack` | None |
| `role-defend` | None |
| `role-naval-superiority` | None |
| `role-air-superiority` | None |
| `role-sea-transport` | None |
| `role-settle` | None |
| `role-diplomacy` | None |
| `role-trade` | None |
| `work-label-road` | None |
| `work-label-irrigate` | None |
| `work-label-mine` | None |
| `work-label-fortress` | None |
| `work-label-airbase` | None |
| `work-label-transform` | None |
| `work-label-clean` | None |
| `continue` | None |
| `cancel-alliance` | None |
| `declare-war` | None |
| `decline` | None |
| `incident-pretext` | `name`, `other`, `action` |

Founding preserves its input limit, suggested name and submit value 0. Disband
keeps 0 keep / 1 disband. Airlift destinations keep city indices and −1 cancel,
followed by 0 cancel / 1 proceed for warnings. Ransom retains 0 refuse / 1 pay.
Espionage pretexts retain 0 decline / 1 act; scenario text retains 0 continue.
Fragments cannot supply response values or executable content. Rule rejection
result fields remain stable; only explanations and work labels are authored.
Ownership and live-token checks precede queries. Scoped notice delivery and
existing failure-prefix ordering remain unchanged.

This content family adds no checkpoints. See the [owner profile](native-owner-state-format.md)
for save admission and [bundled English](bundled-classic.md) for catalog coverage.

## Native production transactions and city-turn choices

The native owner selects 39 `production.*` fragments for existing C06 player
transactions and city-turn decisions, C07 caravan cargo and V07 spaceship-part
selection. Fragments use literal native text parameters, no authored choices,
nonblank output and a 65,536-character rendered limit. Joined cargo reports also
have that aggregate limit. Missing or malformed reached content fails explicitly;
unoffered branches are not fetched. Installed rule/city names and classic-looking
percent/caret tokens remain literal. Numeric operands use invariant decimal text.

| Suffix after `production.` | Allowed text parameters |
| --- | --- |
| `choose` | `city` |
| `option` | `turns`, `stock` |
| `option-expired` | `turns`, `stock` |
| `change` | `previous`, `name`, `percent`, `stock` |
| `change-production` | None |
| `purchase-disorder` | None |
| `purchase-insufficient` | `name`, `price`, `treasury` |
| `purchase` | `name`, `price`, `treasury` |
| `buy` | None |
| `sell` | `name`, `price` |
| `sell-improvement` | None |
| `cancel` | None |
| `close` | None |
| `abandon` | `city`, `unit` |
| `keep-city` | None |
| `abandon-city` | None |
| `cargo-load` | `name` |
| `cargo-report-label` | `name` |
| `cargo-menu` | `city` |
| `cargo-confirm` | `name` |
| `cargo-load-confirm` | None |
| `cargo-again` | None |
| `cargo-food` | None |
| `cargo-empty` | `name` |
| `cargo-row` | `city`, `size`, `text` |
| `cargo-row-nationality` | `city`, `adjective`, `size`, `text` |
| `cargo-demand` | `name` |
| `cargo-supply` | `name` |
| `cargo-back` | None |
| `ship-structural` | None |
| `ship-propulsion` | None |
| `ship-fuel` | None |
| `ship-habitation` | None |
| `ship-life-support` | None |
| `ship-solar-energy` | None |
| `ship-count` | `number` |
| `ship-component` | None |
| `ship-module` | None |
| `ship-full` | `text`, `name` |

Production selection retains signed Core item identities; descriptions use Core
turn/stock estimates and the existing expired-wonder flag. Change, buy and sell
retain 0 decline / 1 accept; denied purchase shows only 0 close and does not
require the buy label. Captured quotes, later live treasury/stock updates and
calculation/failure order remain C06's responsibility. Buying fills stock; it
never creates the item immediately.

Settler abandonment retains 0 keep city / 1 abandon. Cargo menus retain slots
0…3 and report values slot+4; confirmation uses 0 load / 1 choose again, and
reports return with 0. Rows receive only C07's already authorized city facts;
null nationality chooses a separate row fragment. Spaceship components use
0…1 and modules 0…2; full-part retries retain the Core counts and selection.
Spaceship choice remains noncancellable. The text profile adds no checkpoint
support: unsupported pending production operations remain explicitly rejected.
Complete redistributable catalogs and classic resource mappings remain separate.


## Native spaceship reports and launch choices

Native owners select 30 `spaceship.*` fragments for V07 §7's existing ship
selector, status report, confirmation and launch presentation. Each fragment
admits only the following literal text parameters, no authored choices, nonblank
output and at most 65,536 rendered characters. The composed report has the same
aggregate limit. Missing or malformed reached text fails explicitly; unoffered
launch labels and unreached arrival branches are not loaded. Classic-looking
percent/caret tokens and supplied names remain literal.

| Suffix after `spaceship.` | Allowed text parameters |
| --- | --- |
| `none` | None |
| `select` | None |
| `close` | None |
| `cancel` | None |
| `close-report` | None |
| `launch-spaceship` | None |
| `heading` | `adjective` |
| `ruler` | `leader`, `plural` |
| `structural` | `number` |
| `structural-over-capacity` | `number` |
| `propulsion` | `number` |
| `fuel-parts` | `number` |
| `habitation` | `number` |
| `life-support` | `number` |
| `solar-energy` | `number` |
| `population` | `number` |
| `support` | `number` |
| `energy` | `number` |
| `mass` | `number` |
| `fuel` | `number` |
| `fusion-fuel` | `number` |
| `flight` | `number` |
| `success` | `number` |
| `arrived` | None |
| `in-flight` | `date` |
| `confirm` | `number` |
| `keep-building` | None |
| `launch` | None |
| `launching` | `adjective` |
| `continue` | None |

`number` uses invariant decimal text, except flight time is fixed to one decimal
place. Population is the raw Habitation count times 10,000; mass is the prepared
mass times 100. All six part rows use raw counts in V07 order. Any over-limit
part selects `structural-over-capacity` for the Structural row. Fusion chooses
`fusion-fuel`. These are prepared Core values, not catalog calculations.
`date` formats the already-converted saved arrival year with the selected native
calendar labels and active annual/monthly mode. Equality with the current year
still selects `in-flight`; strictly earlier arrival selects `arrived`.

Selection retains civilization values 1…7 and -1 cancel (empty uses 0 close).
The status report retains 0 close and eligible 1 launch; confirmation retains
0 keep building / 1 launch. The confirmation reads current shared success after
the report, preserving V07's accepted-input boundary. Launch presentation retains
its private media identity and noncancellable 0 Continue. Cosmetic playback does
not answer the command. The existing V07 launch executes once after acknowledgement.

This text integration adds no checkpoint state or archive version. Pending ship
operations and unconsumed launch-media interaction deliveries remain explicitly
rejected by owner encoding. Once the desktop has consumed deliveries and the
operation completes, its settled owner can be saved and restored normally.
Complete redistributable catalogs and classic section mappings remain open.
