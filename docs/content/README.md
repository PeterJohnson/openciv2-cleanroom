# Content inventory and acquisition

This inventory began in M0. See the [bundled English profile](bundled-classic.md)
and [desktop audit](../m5-acceptance.md) for current coverage. It separates approved replacement data, cleanroom-authored tests,
user-provided classic content and an external comparison installation. None is
required to build or run headless shell tests.

The desktop content plan covers [M5b classic art](desktop-options.md#m5b--classic-art-on-desktop)
and [M5c sound and Civilopedia](desktop-options.md#m5c--sound-and-civilopedia).
Both start with scenario overrides. See [desktop setup](../BUILDING.md#avalonia-desktop)
for options available in this checkout.

## Approved graphics input

[assets.json](assets.json) records the inspected asset checkout
`c4161c1843e8e06a5cf864e1633b6f6221abb797`, its explicit selection and metadata
hashes. The 840 selected inputs total 277,941,567 bytes: 829 PNGs and 11 JSON data
files. The selection fingerprint is SHA-256 of sorted UTF-8 lines
`<file-sha256>  <decimal-byte-count>  <relative-selection-name>\n`.
Only paths in `runtime-inputs.json` contribute; neighboring art is not selected.

The independently inspected published
[runtime release 2026.11.08.1](https://github.com/PeterJohnson/openciv2-assets/releases/tag/v2026.11.08.1)
is pinned by URL and archive SHA-256 in [dependencies.json](../../dependencies.json).
Its archive hash is `093e791370a3a3724e0acc5b2c08dfbeff22e7efb9b5e9ac77b0f1da839539d4`,
matching the publisher's checksum. The eight payload hashes are retained in
`assets.json`; the ZIP has those files plus `package.json`. The source selection
and release identities are separate observations, not a claim that we reproduced
the publisher's build. No downloaded artwork is committed here.

| Runtime file | Contract/use |
| --- | --- |
| `data/atlas-hd.pack` | C2ATLAS1 index, PNG payloads and optional indexed proxies; 2,105 entries, 249,792,878 bytes |
| `data/fonts.bin` | Legacy C2FONTS2 cache; inventoried upstream, excluded from new-engine runtime/distribution |
| `data/fonts_aa.bin` | Legacy C2FONTAA cache; inventoried upstream, excluded from new-engine runtime/distribution |
| `data/cityview-rects.json` | 62 ordered `[x,y,width,height]` integer rectangles; zero rectangles remain significant |
| `include/hd_layouts.h` | Generated layout tables; treat as versioned data, never include executable code from an untrusted package |
| `data/ATLAS-PROVENANCE.md` | Replacement artwork provenance and limits |
| `LICENSE`, `THIRD-PARTY.txt` | Asset and font notices to retain in distributions |

The asset source's MIT license and runtime notice describe the replacement art
and historical DejaVu bitmap fonts. `assets.json` schema 2 separates all upstream
`packageFiles` from `selectedRuntimeFiles` and `ignoredRuntimeFiles`; only the six
selected graphics/metadata/notice files are eligible for new-engine packaging. The exact historical DejaVu/Wine versions were not
recorded. Noto fonts with OFL notices are authoring inputs, excluded from this
runtime release. Review screenshots, original GIF/DLL/EXE resources, authoring
masters, and original text are not approved runtime distribution inputs merely
because they exist in an asset repository. The complete notice remains with the
package; software dependency notices are separate.

The [stock map art contract](map-assets.md) and its
[semantic binding catalog](map-asset-bindings.json) define the exact map-image
keys, selector families, dimensions, anchors and owner colors for this release.
P02 defines the [minimum visual feature set](../algorithms/P02-map-rendering-and-minimap.md#minimum-map-visual-feature-set);
its [coverage ledger](../validation/map-visual-coverage.md) separates available
art from implemented and verified rendering.

## Free sound, music and video

The [free media baseline](free-media.md) adds 78 sound effects, 11 music tracks,
the Pyramids movie and the Russian herald from the asset repository.
[media.json](media.json) records their separate immutable source pin, explicit
selection, hashes and notices. They are not part of the older graphics ZIP.
The baseline uses these free versions while retaining original/scenario media
as explicit compatibility inputs. Linux desktop playback supports Ogg Vorbis
and animated WebP alongside the existing WAV/AVI paths. Missing movies,
automatic gameplay presentations and other platforms retain separate gates.

## Stock TrueType fonts

The new UI uses the DejaVu Sans, Serif and Sans Mono families identified by the
asset notice, rasterized at runtime. Their exact historical cache-source versions
are unknown. We separately pin the upstream DejaVu **2.37** TTF archive, all twelve
regular/bold/italic/bold-italic faces and their license in [fonts.json](fonts.json).
The Avalonia host currently uses packaged Inter with full font notices. The
DejaVu selection remains the graphics-content input for M2 integration; frontend
rasterization and caches use Avalonia/Skia. Headless tools require no fonts.

## Standalone content and classic compatibility

[The JSON format specification](data-format.md) defines version 1 packs for
rules, city names, production preferences, semantic messages/help/facts/advice, menus,
briefings/credits, conditional council content, encyclopedia topics and events.
The [per-file text inventory](text-resources.md) maps all 31 observed TXT files
and specification-established optional/variant inputs to runtime formats or an
explicit documentation/ancillary disposition. Its [machine-readable ledger](text-resources.json)
records observed filenames and hashes without distributing original payloads.
Native catalogs describe game concepts; the separate classic compatibility
descriptor carries source addresses and slot mappings.
The [owned examples](examples/README.md) illustrate fields and references but deliberately lack complete playable tables
and interaction coverage. [JSON Schemas and a developer checker](schemas/README.md)
validate document structure. Runtime pack resolution, typed gameplay and native
rule admission are implemented in the [content runtime](../m1-content-runtime.md).
[City-production preferences](../m1-classic-text.md) now have native validation
and application plus an incremental classic reader.
The three M1 classic-to-native converters are enumerated by
[M1-02](../m1-closeout.md#m1-02-content-and-conversion-matrix). Complete semantic
pack validation and reverse/full-resource conversion remain separate work.
The [bundled English desktop pack](bundled-classic.md) supplies the approved stock
rules/names and independently authored presentation for registered native consumers. The provenance inventory below does not expand M1's closed scope.

Standalone play must work without original text files. Users may select original
or scenario text through compatibility adapters that retain the owning algorithm's
parsing, fallback, conversions and meaningful partial effects. Both paths feed
shared gameplay models; JSON does not change AI/map generation or classic
save/wire formats. Track user-import provenance after conversion as well.

## Built-in gameplay data

The [first-wave formats](gameplay-format.md) and [shipped defaults](../../data/gameplay/classic-mge-5.4.0f/README.md)
cover calendar, spaceship, government, difficulty, combat and scoring values
previously fixed in the executable. Schemas, source pins and an offline developer
loader validate these complete component scopes. Portable C# loading now
produces immutable typed values with classic/custom profile gates; the [desktop audit](../m5-acceptance.md) records integrated gameplay cases. The [assessment](built-in-gameplay-data.md)
tracks later candidates; further component extraction is deferred until
implementation reaches the owning mechanics. Changed operands require explicit
custom mode and do not inherit the classic-default original-file/peer compatibility
claim.

## Stock rules, text and other inputs

| Input | Current inventory and distribution policy | Follow-up |
| --- | --- | --- |
| Default rules, leader/tribe and city names | Native/classic rule readers and city-name providers are implemented with fixed identity mappings and paired authored checks. User-approved stock rule/name/preference/compatibility components are now bundled with their original conversion receipt; see [the data README](../../data/gameplay/classic-mge-5.4.0f/README.md). Current package generation, founding and owner restoration use them without original file access. F03/C01 own `RULES`/`CITY` effects. | Complete presentation/default locale packs and comparison profiles remain open; the omitted terminal name selector and empty CITYPREF policy retain their recorded limits. |
| UI messages, labels, help, tutorial and editor text | JSON messages/inputs/defaults, named help/facts and production advice are specified; indexed/source bindings live in the compatibility descriptor. Bundled English covers registered desktop consumers. The per-file inventory includes GAME/LABELS/ADVICE/HELP/DEBUG/HERALD/TUTORIAL and PEDIA templates/facts. | Keep the consumer inventory and classic override checks aligned with new callers. |
| Menus, council, briefings and credits | JSON action trees, named council opinions/dialogue and scenario-ID document associations cover the established runtime families. Original text/art are not bundled. MAPMENU companion actions and unconfirmed LEADERS/SC consumers are explicitly distinguished. | Main desktop native action trees now route existing controls, including pending Save and hotseat barriers. Original MENU rows now use captured F03 inputs and fixed command bindings; unsupported classic actions are disabled. The bundled profile covers registered desktop actions. Preserve the documented limits on unsupported commands. |
| Civilopedia and descriptive text | Bundled English supplies original replacement prose and live rule facts. P08 owns classic DESCRIBE/PEDIA compatibility and semantic consumers. | Preserve topic identities and observer disclosure on both paths. |
| Scenarios, events, rules overrides, city preferences | Native preference validation/application and classic CITYPREF loading have paired authored checks; see G13 and G14 for executed events and measured exchanges. No playable scenario corpus is bundled. | Preserve the documented conversion and interchange limits. |
| Sound, music and movies | [Pinned free baseline](free-media.md): 78 effects, 11 music tracks, Pyramids movie and Russian herald; independent of the graphics ZIP. | Preserve original/scenario compatibility, retain automatic desktop callers and fill remaining movie/herald/council content gaps. |
| Classic saves/maps/scenarios and imported graphics/text | User inputs, not a source of automatically redistributable stock content. Never scan unrelated directories or silently replace custom content. | M1-04: fixed file corpus and current-export checks; M2–M6: wider content, formats and mode interoperability. |
| X02 foundation vectors | 57 authored F01/F02/W01 fixtures with hashes/provenance in the registry. No original execution claimed. | M1-03: fixed review/execution denominator; later operation families join their owning milestones. |
| Shell and metadata test data | Authored shared cases and temporary synthetic metadata/pack containers in `tests/`. No original assets or full font payloads. | Extend as contracts arrive; synthetic container acceptance is not glyph/PNG decoding evidence. |
| Original executable and installation resources | Executable remains an external comparison target, absent from this checkout/build. Only the expressly approved converted stock data above is bundled; approval does not extend to Civilopedia or other installation prose. | `original-access` below. |

These gaps are tracked as `stock-content`, `runtime-font-platforms`, and
`asset-runtime-release` in the [coverage ledger](../conformance/coverage.json).
They do not prevent M0's content-independent test/build skeleton.

## External original-game comparisons

Provision a separately licensed Civilization II Multiplayer Gold Edition
**5.4.0f, patch 3** installation on an external Windows machine or a documented
compatibility environment. Do not acquire an executable from reconstruction
repositories, package it with this project, or link it into any target. Access is
now available through the user-supplied Windows installation at
`C:\Projects\civ2\Civ2` (2026-11-13). Its `civ2.exe` matches the target hash below.
Seven original raw maps and 21 current saves were used in recorded decode/encode observations with source
preservation. Later isolated Windows runs captured original LAN discovery/ID
responses and [actual acceptance of two byte-preserving save exports](../m1-original-text-observations.md),
including original city founding and resave between them. These are bounded
checks: full live-session interchange and original-peer sessions remain open.
The [Windows handoff](../m1-windows-handoff.md) preserves the earlier Linux
stopping point; current scope is in the [M1 audit](../m1-validation.md).

An independent driver should receive an explicit installation path and a separate
scratch/output directory. Before running a case, hash the executable, record its
version/platform and hash every selected input. The existing vectors name image
`edd3cead9eb76eeb49cb29a23029e7717807b626a1c88addf4c3432a21120c5c`;
verify it rather than assuming the installed edition matches. A different image
requires a separately labeled comparison profile and reviewed evidence.

Start M1 with bounded F06 save/load exchanges and N05 discovery/handshake
observations, then cover the X02 G03/G13–G18 variants in both host roles. Use
ordinary supported inputs and externally visible files, packets, screens or
interaction outcomes; do not instrument or port executable internals. For random
work, follow X02's controlled-choice/distribution policy and per-operation network
authority instead of expecting independent original sessions to share a seed.

Record setup, actions, stop boundary, observed outputs, target/input hashes and
capture provenance. Keep proprietary inputs/captures external unless separately
approved for distribution; publish small independently authored fixtures and
bounded reports where allowed. A cleanroom regression snapshot is never an
original golden. Preserve failed, partial and inconclusive runs and the smallest
remaining evidence gap. Stock CI must continue to pass without this installation.
