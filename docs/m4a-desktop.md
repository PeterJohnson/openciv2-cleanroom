# M4a desktop work record

M4a is complete for desktop, qualified on Linux on 2026-11-27. The
[acceptance audit](m4a-acceptance.md) covers all four slices of the
[implementation plan](implementation-plan.md#m4a--configurable-rules-and-pure-lua-hooks)
and [customization design](rule-customization.md). Browser delivery and
cross-platform qualification are deferred. Required shared Lua adapter maintenance
checks remain distinct from delivery qualification; record any new platform gap.
The [resource policy](performance/rule-hooks.md) selects the in-process numeric
profile and records its limits and reference budgets. Sections below are the
historical increment record; their earlier open-work statements retain that
point-in-time scope and are superseded by the final audit.

| Slice | Current evidence | Desktop acceptance |
| --- | --- | --- |
| M4a-01 definitions/binding | Complete classic behavior data, strict versioned loading and ID binding, ordered evaluator, rejection values and provenance; generated/loaded binding; exact-source custom save capsules with installed-rule checks, autosave rotation and replay identity; explicit hook source descriptors/provider identity and ordinary owner continuations | Complete; native selection, replacement, resume, replay and failure checks pass |
| M4a-02 requirements | C06 location/dependency/plant policies feed production menus, commands, A02 and transfer repair; W04 bound player/menu, direct/queued completion and AI reads; configured terrain/building rejection messages and separate classic notices; custom generated owner turns/save/load/replay and native UI checks | Complete, including ordinary hook variants |
| M4a-03 modifiers | C03/C04 content, C08 Barracks upkeep and U02 naval movement consume ordered bound operands; custom arithmetic, live facts, failure prefixes, AI consumers, loaded owner rounds/save/load/replay and native upkeep display are verified | Complete, with separate city/owner/AI and naval checks |
| M4a-04 pure Lua | Primitive runtime isolation/resource checks and profile-2 allocation guards; explicit provider binding reaches W04/C03/C04 and actual generated/loaded owners with exact save/replay and source/provider mismatch rejection; equivalent classic/data/Lua native game measurements and collision-read stress evidence | Complete under the selected operation limits and reference budgets; native/WASM adapter checks pass |

The content API is documented in [rule-behaviors-format](content/rule-behaviors-format.md).
Desktop selection captures custom definitions and explicit hook providers. No custom
rule is silently installed into an existing M4 game. Existing M4 closeout evidence
retains its original scope.

The initial validation also found stale existing gameplay-ledger source pins for
F04 and U06. Review against the pinned repository revisions found changes to F04
city analysis/observation records and U06 viewer selection, cooperative combat
yields and casualty ownership; the extracted calendar and combat operands were
unchanged. Their source hashes were refreshed without changing gameplay values.

## Definitions foundation validation

Root and optional desktop Release builds pass with zero warnings/errors; both
solutions pass formatting and verify-no-changes. The
foundation receipt `build/test-results/m4a-definitions-native-final.json` passes
2,086 groups and binds 1,040 compiled inputs (SHA-256
`fce27817ffa1186bdb4c27de71f6b606b7911486050dd59dd1fa86e03fcf3332`).
Native xUnit passes 2,121 tests, with the two existing platform/audio skips.
Schema checks validate 24 schemas; the behavior ledger covers 55 bindings/210
leaves. The three new schema/provenance tests, 29 existing schema tests, 20
gameplay-data tests, eight source-identity tests and three coverage-validator
tests pass. Coverage accounts for 245 families and all 2,086 shared groups.

These results qualify content admission and the pure evaluator foundation only.
They do not qualify custom gameplay callers, save/load/replay or Lua hooks.

## Ordinary owner binding and replay identity

Generated and loaded owners now bind the explicit bundle before installed rule
tables reach gameplay. The selected semantic gameplay/behavior hashes, resolved
bindings and normalized installed tables form an immutable `GameRuleIdentity`.
The replay codec writes version 4 and the runner rejects missing/mismatched rule
identity before attaching a recorder or executing inputs. Historical versions
1–3 remain decodable for inspection. Custom scenario selection rejects before
scenario effects; M5 owns that extension scope.

Shared cases exercise native semantic IDs through actual F05/F06 owners, failed
candidate isolation, a fresh classic game after a custom selection, custom
two-round replay, rule/binding mismatches and versioned codec admission. The
conquest/nuclear authored fixtures now preserve each target unit's identity when
copying another unit's combat values; strict binding no longer tolerates their
accidental duplicate identities.

Root and optional desktop builds pass with zero warnings/errors; root and desktop
formatting/verification pass. `build/test-results/m4a-owner-native.json` passes
2,090 groups and verifies 1,044 compiled inputs (SHA-256
`ed546137505f4548e4ea6584ad15e4dd97400a24f76fbc81e14b956b74cddef8`).
xUnit passes 2,125 tests with the two existing platform/audio skips. The coverage
validator accounts for all groups; behavior provenance and the eight identity/
three coverage-validator tests pass.

The isolated desktop receipt `build/test-results/m4a-owner-desktop.json` passes
eight checks across two generated human/AI rounds. Recorded version-4 replay
produces identical classic save bytes (SHA-256
`a2051ba957edc8383c9a462494ca9bcb1d895d556abae780e588ca4e51654ec4`),
and `tests/desktop_replay.py --require-runs` passes 20 launcher rejection/output
checks. An initial wrapper invocation included an unsupported `--` separator and
did not launch the game; the corrected isolated invocation produced this receipt.

This increment qualifies owner binding and replay rejection, not a custom desktop
launch or resumable custom save. Ordinary save metadata/capture, desktop selection,
mechanic/AI migration and hooks remain open. Existing classic save bytes are
unchanged; no custom continuation claim is made for an unmarked classic export.

## Custom ordinary save continuations

`GameplayContent` retains exact selected sources in an immutable, bounded archive;
ordinary owners reject a missing/inconsistent archive before candidate setup.
The [rule continuation capsule](content/rule-continuation-format.md) stores that
archive, effective identity and classic world bytes outside reserved fields.
`SaveContinuation`/`LoadContinuation` are real owner operations. Load verifies
the selected installed rules before constructing gameplay, while custom F04
autosaves preserve current/backup rotation using `.oc2save` names. Replay version
5 distinguishes capsule saves and explicit classic recovery exports, hashing
actual attempted output even on write/close failure. Ordinary F06 loading still
uses explicit fresh RNG seeds; this is not a full-engine/VM checkpoint.

Four shared groups cover source closure and hash checks, malformed capsule and
metadata admission, generated-to-loaded identity, changed-rule rejection without
replacing the active owner, backup rotation, open/write/close failures, mixed save
kinds, and loaded custom full-turn replay with exact capsule output. A valid F06
edge case permits stored events without scenario flags; custom continuations now
reject that case as well as flagged scenarios, before their effects. Classic
scenario loading remains available and cannot claim a custom continuation export.

Both required solution builds and formatting/verification pass. The final native
receipt `build/test-results/m4a-continuation-native-final.json` passes 2,094 groups
and verifies 1,050 compiled inputs (SHA-256
`ee831201381574234b6f6f825d3a336cbe62d933af1f3eee5e4881aa7c51565f`).
xUnit passes 2,129 tests with the two existing platform/audio skips. The 29 schema,
20 gameplay-data, three behavior-ledger, eight source-identity and three
coverage-validator tests pass; coverage accounts for every shared group.

`build/test-results/m4a-continuation-desktop.json` passes eight checks across two
classic generated rounds, including exact recorded replay. Its save digest remains
`a2051ba957edc8383c9a462494ca9bcb1d895d556abae780e588ca4e51654ec4`.
The native replay rejection/output driver passes 20 checks. This desktop run uses
the existing classic profile; custom desktop selection/resource capture and its
native acceptance remain the next join. The format-5 custom save/replay evidence
above is through actual portable owners. Mechanic/AI migrations and Lua remain open.

## Desktop selection and captured replay

The ordinary setup screen and generated/loaded command-line paths accept an
explicit gameplay manifest. The native mount freezes only declared sources;
custom games display their bundle ID and save `.oc2save` continuations. Loading a
continuation uses its saved bundle and rejects a conflicting external selection.
Desktop replay profiles `/2` capture the manifest, components/behaviors and source
identities. Replay verifies the closed resource set and reconstructs from captured
bytes, including exact custom saves, with original input directories unavailable.
This joins the existing Session rules and capsule operations to the real desktop.

`python3 tools/dotnet/rule_inputs.py NEW_DIRECTORY` creates the authored selection
fixture from repository data (custom ID and a changed Fortress requirement). Pass
its `gameplay.json` to either native runner's `--gameplay`. The selected behavior
is bound and retained here; its gameplay gate is not yet migrated, so these
receipts establish selection/persistence rather than the custom mechanic's effect.

Root and optional desktop builds pass with zero warnings/errors, along with both
required format and verify-no-changes runs. The native receipt
`build/test-results/m4a-selection-native.json` passes 2,094 groups and verifies
1,050 compiled inputs (SHA-256
`4ae759d1baf2b194d2df0234231526f2fe4f20a1e36eb6ba1e50d55c4c6cb5ea`).
xUnit passes 2,129 tests with two existing skips. Schema (29), gameplay-data (20),
behavior-ledger (3), identity (8), and coverage-validator (3) tests pass.

Native receipts `m4a-selection-preset.json`, `m4a-selection-load.json` and
`m4a-selection-setup.json` under `build/test-results/` pass 9, 8 and 9 checks,
respectively. Preset and loaded runs each traverse two human/AI rounds; all three
replay to exactly matching custom save bytes after original inputs are removed.
Launcher rejection/output checks pass 24 preset, 31 loaded and 39 setup cases,
including missing/changed rule sources and malformed captured saves/transcripts.
`m4a-selection-isolation.json` passes 11 graphical checks in the regular desktop
build without scripting: failed rule candidates and cancellations preserve the
active game, a fresh custom replacement reproduces its save, and a subsequent
default game restores the classic bundle. Browser delivery remains deferred.

## C06 building policy callers

`BuildingAvailability` now evaluates the selected location, dependency and plant
conditions in their existing order. Own prerequisites, the no-city early return,
stored presence and the separate wonder/spaceship rules remain in their owners.
Production menus and player commands, A02 recommendations and transferred-city
repair use this shared path. Existing completion semantics are unchanged: a saved
production item does not gain a new eligibility check at completion.

Core's immutable classic policy data is generated from the shipped behavior JSON
and the binder's explicit canonical IDs. Bare rule tables have an explicit classic
default; ordinary owners install their selected bindings. Both classic and custom
queries use the same evaluator without parsing JSON. The behavior validator checks
the generated source, and a shared test compares it with actual content binding.

Four shared groups cover default equality, replaced location/dependency/plant
rules, mandatory gates and no-city behavior, nonrecursive dependencies, changed
live prerequisites, pure repeated observations, command rejection, AI advice and
transfer repair. An actual generated custom owner founds a city, exposes the
changed menu, traverses a human/AI round and saves/replays an exact rule capsule;
a fresh default owner exposes the classic choice. An older espionage fixture
copied a unit's ID along with its statistics; it now gives the authored Diplomat
its own ID while preserving its display name so strict binding can admit it.

Root and optional desktop formatting/verification and builds pass with no
warnings/errors. `build/test-results/m4a-buildings-native.json` passes 2,098 groups
and verifies 1,052 compiled inputs (SHA-256
`60a75c8f9e03802a446cc5c83fb763fb43dfa5fd838c133b275a9fbc1e1be133`).
xUnit passes 2,133 tests with two existing skips. Behavior provenance/generated
data, identity and coverage checks pass. The nine native checks in
`m4a-buildings-classic-desktop.json` include two rounds and exact replay; the save
still matches the established classic digest
`a2051ba957edc8383c9a462494ca9bcb1d895d556abae780e588ca4e51654ec4`.

W04 caller migration, configured rejection presentation, modifiers and Lua remain
open. This is the building-policy portion of M4a-02, not completion of that slice.

## W04 terrain policy callers

Terrain work now consumes bound worker-role, transform-type and technology
requirements at the original player gates. Direct and queued execution retain
their own admission, progress and conversion bypasses. Road and farmland
completion reread live policy. The corresponding AI terrain goal, improvement,
worker, colonist and fortress planning reads use these definitions without changing
scoring, scans, ties or AI role admission.

The owned unit menu and command failures share structured rejections with typed
configured references. Session resolves current installed names; foreign/stale
queries reject before evaluation, and notices retain owner recipients. The desktop
terrain menu enables available work and explains disabled choices. V03 tutorial
notices retain their separate installed prerequisites; custom requirements do not
implicitly redefine those notices.

Six shared groups exercise every replaced gate, live changes, conversion bypasses,
direct/queued execution, matching AI reads, repeated pure observations, scoped
messages and the independent farmland notice. An actual generated owner constructs
a custom fortress through four human/AI rounds, saves/replays identical custom
bytes and loads the completed feature in a new owner.

Both solutions pass required formatting and verification and Release builds with
zero warnings/errors. `build/test-results/m4a-terrain-native.json` passes 2,104
groups and verifies 1,055 compiled inputs (SHA-256
`f01f69f6a4c18f4034441d35cbfa400172e1f29a63ecf467c79222923fd81b7e`).
xUnit passes 2,139 tests with two existing skips. Behavior data/provenance,
source-identity and coverage checks pass.

Native `m4a-terrain-regular-desktop.json` passes 11 checks without scripting;
`m4a-terrain-desktop.json` passes 12, including the configured denial, graphical
work command, four human/AI rounds, completed fortress and exact captured replay.
The work-menu screenshot was reviewed with its buttons visible. The initial
driver attempt left the command console expanded and clicked below the viewport;
the driver now collapses it before selecting terrain work. The nine checks in
`m4a-terrain-classic-desktop.json` preserve the established classic save digest
`a2051ba957edc8383c9a462494ca9bcb1d895d556abae780e588ca4e51654ec4`.
C06 rejection presentation, modifiers and Lua qualification remain open.

## C06 owned rejection presentation

The existing C06 eligibility walk can now return an ordered reason. Its boolean
AI path avoids rejection objects. Own prerequisites, the no-city early return,
stored presence, selected location/dependencies/plant conditions and separate
wonder/spaceship gates keep their order. Configured building and wonder exclusions
retain typed references and current names; compound conditions use a generic
reason when naming one leaf would misstate the condition.

Owned production queries return denied nonunit items separately from eligible
choices. The ordinary production command captures the same evaluation while
building its list, after the original calculation/advice prefix, and returns its
reason without a second rule evaluation. The city Production tab exposes an
expandable list of unavailable buildings and wonders. Foreign/stale city targets
return no details, and read-only queries do not calculate cities or consume RNG.

Two added shared groups exercise ordered dependency/prerequisite messages,
configured names, active-wonder exclusions/obsolescence, no-city bypasses,
mandatory presence, changed live knowledge, pure repeated observations and
observer scope. The existing generated-owner case now records a rejected custom
Barracks command and verifies its exact save/replay alongside a human/AI round.

Both solutions pass required formatting/verification and Release builds with zero
warnings/errors. `build/test-results/m4a-building-messages-native.json` passes
2,106 groups and verifies 1,055 compiled inputs (SHA-256
`29bfcf2e4d0268bc33c429d3b569824bde42d173c4ff9801af034b285612862b`).
xUnit passes 2,141 tests with two existing skips. Behavior provenance/generated
data, source-identity and coverage checks pass.

`m4a-building-messages-desktop.json` passes 11 native checks: the configured
Barracks command denial, visible city Production reasons, two human/AI rounds and
exact captured custom replay. Its production screenshot was reviewed. The nine
checks in `m4a-building-messages-classic-desktop.json` preserve the classic digest
`a2051ba957edc8383c9a462494ca9bcb1d895d556abae780e588ca4e51654ec4`.
This qualifies M4a-02's data-only callers. M4a-03 modifiers and M4a-04 hooks,
identity extensions, performance budgets and adapter qualification remain open.

## M4a-03 city, upkeep and movement operands

The six building-content operands and Cathedral gate now feed C03 and C04 at
their existing calculation points. Their distinct order, individual writes and
mood normalization remain separate. C08 reads the two Barracks operands after
difficulty adjustment and before Adam Smith, government exemptions and payments.
The disabled first-prerequisite walk remains an explicit live operation. U02
applies the naval operand in road-movement units before wonder bonuses, damage
scaling and domain rounding. Its existing detached-unit API supplies the actual
type to rule evaluation; it does not invent a storage slot. Signed custom
arithmetic wraps in the mechanic, including subsequent naval additions/rounding.

Six shared groups cover each custom operand, live knowledge/requirement changes,
negative/overflowing operands, unchanged later exemptions, disabled walks/cycles,
forced losses, and partial city/payment effects on failure. A02 consumes the
actual prepared city calculation; its cached query does not gain a new full
calculation. A05 transport retasking uses the custom full naval allowance while
preserving its distance test. An authored ordinary save contains facilities and
a ship; real F06/F04 owners apply the selected rules through two human/AI rounds,
custom save/load, exact replay and a separate classic owner.

Both solutions pass required formatting/verification and Release builds with zero
warnings/errors. `build/test-results/m4a-modifiers-native.json` passes 2,112 groups
and verifies 1,056 compiled inputs (SHA-256
`2f60e81c2ce698d38145e2ca3d95f3e093b440ee0a6fac91e55e0c863d2953d1`).
xUnit passes 2,147 tests with two existing skips. Behavior provenance/generated
data, source-identity and coverage checks pass.

`m4a-modifiers-desktop.json` passes nine native checks over the authored ordinary
save: the city report visibly lists Barracks upkeep 6, two human/AI rounds finish,
and captured replay produces identical custom continuation bytes. Its city-tab
screenshot was reviewed. `m4a-modifiers-classic-desktop.json` also passes nine
checks and preserves the established classic save digest
`a2051ba957edc8383c9a462494ca9bcb1d895d556abae780e588ca4e51654ec4`.
M4a-04 and its hook/provider identity work remain required before M4a completion.

## M4a-04 primitive runtime pilot

`LuaRuleHook` reuses only the pinned Lua-CSharp 0.5.8 compiled prototype. Every
invocation constructs a new state, environment, library table and module closure,
including fresh module upvalues. Its Contracts boundary accepts owned Boolean/
signed-int32 fields and returns one validated Boolean or bounded integral operand.
Only declared fields are readable; writes and undeclared reads fail through an
uncatchable cancellation path. Diagnostics contain the public hook/site and a
fixed code, never captured facts, raw script errors or inner exceptions. Module
execution and the exported function share the invocation's budgets.

The provisional numeric profile admits 4,096 UTF-8 source bytes, 256 lexer tokens,
16 nesting levels, 16 input fields, 64 stack slots and literal table capacities,
8,192 instructions, 128 calls and 32 call-stack frames. It excludes concatenation
and varargs. The installed functions are `assert`, `error`, `pcall` and math
`abs`, `ceil`, `floor`, `min`, `max`; no host/game services, string-building
library, loader, clock, RNG, coroutine or mutable shared library is exposed.
These are pilot admission bounds, not the final measured gameplay budgets or a
per-hook heap cap. Allocation measurements do not govern deterministic outcomes.

Two runtime findings have explicit regressions. The interpreter's own depth
error is catchable by `pcall`, so a call hook enforces the depth budget first.
In this pinned runtime, call instrumentation retains host frames during tail
calls even though Lua's frame count stays flat. The total-call budget stops that
path before host-stack exhaustion and also bounds repeated protected errors.
Budget failures cannot become successful results through protected calls.

The six new shared groups cover numeric/Boolean results, repeated fresh execution,
global/upvalue/library mutation attempts, read-only/owned inputs, forbidden APIs,
wrong output shape/type/range, sanitized failures, cancellation, source limits,
call/depth/instruction limits, sparse numeric keys and allocation adversaries.
All 28 Lua groups pass on native and WebAssembly, with equal production-task
outcomes: `build/test-results/m4a-hook-pilot-native.json` binds 762 compiled inputs,
and `m4a-hook-pilot-browser.json` binds 764. This is adapter maintenance evidence,
not browser game delivery. The existing desktop worker heap/framing tests pass.
Native gameplay xUnit passes 2,147 tests with the two existing skips. Root and
both optional solutions build; required formatting/verification passes. Browser
publication uses the existing `/tmp/oc2-dotnet-sdk-overlay` because the system SDK
pack lacks the pinned runtime archive required for notices; the verified archive
and notices were retained, not bypassed.

`build/test-results/m4a-hook-process-pilot.json` records five interleaved trials
per mode on this Linux host. Each fresh process measures compilation, its first
invocation, 1,000 repeated calls, and eight calls of each allocation adversary.
The limited worker checks its effective 128 MiB managed-heap limit before Lua
execution. The measured medians are:

| Measurement | Ordinary process | 128 MiB worker |
| --- | ---: | ---: |
| Cold compilation | 34.48 ms | 23.86 ms |
| First invocation | 11.62 ms | 11.59 ms |
| Repeated invocation | 18.14 µs | 16.62 µs |
| Repeated invocation allocation | 13,904 bytes | 13,904 bytes |
| Entire process/batch, including report output | 176.61 ms | 146.54 ms |

The three sampled allocation adversaries allocate roughly 252–415 KB per call
and stop at their declared instruction/call budget. These are observations, not
a proof of a universal heap bound. The process comparison runs the same bounded
primitive profile; it does not qualify a production asynchronous IPC adapter,
per-call round-trip latency or total process/RSS isolation.

At this primitive-pilot commit, gameplay still rejected nonempty hook manifests.
Descriptor/source closure, provider identity and ordinary owner bindings were
subsequently added in the slice below. The runtime-only pilot did not close an
M4a exit gate; resource-model qualification and game-workload evidence remain
required.


## M4a-04 ordinary hook bindings and continuations

The explicit gameplay-v2 hook descriptor now declares source hash, export,
primitive inputs, result domain and replacement site. Loading captures shared
sources once and never executes them. Binding resolves each declared fact under
the site's existing input contract and requires an explicit compiler with the
matching numeric profile and canonical identity. The optional Lua compiler pins
its API, resource profile, Lua-CSharp version and compiled provider inputs.
The displaced data condition/operand is not evaluated, and a fault never falls
back to it. Installed executable objects stay outside published rule snapshots.

Generated and loaded ordinary owners pass the selected provider through rule
installation. Hook games use format-2 rule identity with binding/provider hashes;
data-only games retain byte-identical format-1 identity. Canonical identity
serialization now uses generated metadata, verified against the prior native
reflection encoding. Custom capsules retain exact Lua sources; candidate load
and replay reject changed sources/providers before replacing an active owner.

Four new foundation groups cover admission, fact binding, ordinary mechanic
callers and actual owner continuations. Two shared Lua groups run those mechanic
and owner cases with the real compiler. W04 reads live Radio knowledge; C03/C04
compute a Colosseum operand from Electronics and actual city size. A failing C04
hook preserves its already-applied base effect. A loaded owner completes two
human/AI rounds, saves and replays to identical capsule bytes, snapshot and RNG.
Extra direct hook reads change neither state nor RNG and need no replay entries.
Fresh classic owners do not retain the previous executable rules.

Native gameplay xUnit passes 2,152 tests with the two existing platform/audio
skips. The foundation receipt `build/test-results/m4a-hook-bindings-foundation.json`
passes 2,116 groups and verifies 1,060 compiled inputs (SHA-256
`a2728e775c1b6eb530130bcf310504321ce202fccb3c7e1bb99130f892d447e5`).
All 30 shared Lua groups pass on native and WASM with equal production-task
outcomes. `build/test-results/m4a-hook-binding-native.json` binds 1,082 compiled
inputs; `m4a-hook-binding-browser.json` binds 1,084. The desktop worker
heap/framing checks pass. Root and both optional solutions build without warnings;
required formatting and verification pass. Coverage accounts for 245 families
and 2,116 shared groups. Schema/provenance and identity/coverage tooling checks
pass. Existing package versions and hashes are unchanged; lockfile additions
only describe the shared test project references. Browser publication retains
the previously documented SDK archive overlay and verified notices.

Desktop provider selection/captured replay, full owner-fault qualification,
resource-model selection, and classic/data/Lua turn/AI/UI workload measurements
remain open. The shared WASM adapter checks maintain the Lua dependency; they do
not extend the desktop-only product scope.


## M4a-04 desktop provider and captured replay

The optional desktop launcher supplies `LuaRuleHookCompiler` through preset and
interactive generated games, ordinary loads, custom capsule loads and accepted
replacement owners. `--human` provides manual play without attaching a player
script. Player-script launches use the same rule provider. Captured single-game
and replacement replay reconstruct every owner with that provider and reject
incompatible rule identity through the ordinary owner checks. The ordinary
launcher still has no Lua dependency and rejects a nonempty hook bundle.

The native fixture binds Lua fortress/airbase eligibility, Barracks upkeep and
Colosseum content. Explicit declared script sources are copied and retained by
the driver; adjacent files are not discovered. The following isolated native
receipts each verify 847 compiled inputs:

| Receipt in `build/test-results/` | Checks | Observed scope |
| --- | ---: | --- |
| `m4a-hook-desktop.json` | 12 | Lua terrain menu/command denial, queued fortress completion, four rounds, exact custom save/replay |
| `m4a-hook-manual-desktop.json` | 12 | Same terrain callers and rounds with no player-script controller |
| `m4a-hook-modifier-desktop.json` | 9 | Authored loaded city visibly shows Lua Barracks upkeep 6; two rounds and exact custom save/replay |
| `m4a-hook-setup-desktop.json` | 13 | Interactive setup, failed/cancelled candidates, exact fresh replacement, return to classic, three-owner captured replay |
| `m4a-hook-resume-desktop.json` | 8 | Manual custom-capsule load without an external bundle, unchanged full rule/provider identity, two further rounds |
| `m4a-hook-classic-desktop.json` | 9 | Classic two-round save/replay retains digest `a2051ba957edc8383c9a462494ca9bcb1d895d556abae780e588ca4e51654ec4` |

Terrain and upkeep screenshots were inspected. Captured replay runs after the
original content, rule and save paths become unavailable. The three-owner capsule
also passes all 16 sequence checks; the terrain capsule passes 24 rejection/output
checks. `desktop_hook_admission.py` verifies missing-provider rejection, sanitized
compile diagnostics and Lua-free ordinary dependencies. Desktop worker heap and
framing checks pass. A failed resume-driver attempt exposed incorrect underscore
keyboard input; the corrected driver deliberately includes an underscore in its
temporary path, and the resumed run passes.

Required root/optional formatting and verification and the optional desktop
Release build pass. Shared Lua artifacts were rebuilt after the source-bound
content documentation changed; stale reports were rejected rather than relabeled.
The refreshed `m4a-hook-desktop-native-lua.json` and
`m4a-hook-desktop-browser-lua.json` receipts pass all 30 shared task/resource/hook
groups, bind 1,082/1,084 compiled inputs, and have equal production-task outcomes.

Resource-model selection and full-game classic/data/Lua workload measurements
remain open. Final failure qualification must preserve hook/site diagnostics
through command handling, handle pure observation failures safely, and prove the
owner's continuation status without rerunning already-committed mechanics.
Desktop wiring and these successful-path checks do not close those gates.


## M4a-04 hook failures through commands and observations

Command admission and continuation handling now retain the hook ID, site and
sanitized failure code. A failed hook never substitutes a default operand.
Pure observation failures clear stale panel observations and disable affected
choices while retaining safe diagnostics. The desktop closes a failed city
calculation and requires an explicit user action to retry it; its normal report
refresh loop no longer issues another mutating preparation automatically.

The new shared owner-failure group exercises admission rejection, repeated pure
terrain-query failures without world/RNG changes, and an actual rejected terrain
operation. A confirmed Library sale then fails in its later city calculation:
the Library removal, treasury increase and committed transaction sound remain.
That command leaves the owner usable under its normal failure contract. A later
turn failure stops the owner without another queued advance; replay reproduces
both failures, the stopped snapshot and RNG. A failing naval status query clears
stale panel values and a subsequent valid refresh recovers. The optional suite
executes these cases with the real Lua compiler, not just the Lua-free double.

Required root/Automation/Desktop.Automation formatting and verification pass.
All three Release builds pass without warnings/errors. Native xUnit passes
2,153 tests with the two existing platform/audio skips. The foundation receipt
`build/test-results/m4a-hook-failure-foundation.json` passes 2,117 groups and binds
1,061 compiled inputs. Coverage accounts for all groups; the eight identity and
three coverage-validator tests pass.

The native and WASM receipts `m4a-hook-failure-native-lua.json` and
`m4a-hook-failure-browser-lua.json` pass all 31 shared task/resource/hook groups,
bind 1,083/1,085 compiled inputs, and have matching production-task outcomes.
The desktop worker heap/framing tests also pass. These shared browser tests are
maintenance evidence; browser product qualification remains deferred.

The isolated native receipts `m4a-hook-failure-query-desktop.json` (three checks)
and `m4a-hook-failure-city-desktop.json` (two checks) verify safe diagnostics,
disabled terrain choices, command failure prefixes and absence of automatic
retries. The city check performs the actual confirmation through the UI and
observes the Library becoming eligible for production again. Both screenshots
were inspected. Initial driver attempts exposed a collapsed-menu assumption and
an authored fixture missing Writing; the corrected fixture and driver pass.

Successful-path regressions also pass: `m4a-hook-failure-classic-desktop.json`
has nine checks with two rounds and exact recorded replay; its classic save still
has digest `a2051ba957edc8383c9a462494ca9bcb1d895d556abae780e588ca4e51654ec4`.
`m4a-hook-failure-terrain-desktop.json` passes twelve checks covering manual Lua
terrain menus/commands and queued work over four rounds. Each desktop receipt
verifies 847 compiled inputs.

Resource-model selection, adversarial resource qualification and measured
classic/data/Lua full-turn, AI and UI-query workloads remain open. This increment
closes the command/observation failure join, not the M4a milestone.


## M4a-04 deterministic allocation guards

A resource review of the pinned Lua-CSharp 0.5.8 source (NuGet repository commit
`c735770a21407226cfd1204bbe11a25de27cddf9`) found that a small number of
near-capacity integer writes can repeatedly double a table's backing array.
Instruction counts alone therefore did not adequately bound allocation. A bounded
fourteen-growth probe allocated 6,305,550 bytes per invocation before the fix.
No dependency code or package pin changed.

Numeric pilot profile 2 adds deterministic pre-instruction charges: 64 table
creations, 128 closure creations, 256 writes and a maximum positive integral table
key of 256. List initialization charges each value, including multiple returns.
The existing source, prototype, instruction, call and depth limits remain. The
host explicitly charges the module's first instruction because the runtime's
initial count interval skips it. Counters span module and function execution;
`pcall` cannot catch or reset them. Profile 1 rejects explicitly rather than
silently changing old hook save/replay semantics. Data-only identity is unchanged.
These are limits on admitted script operations, not a per-invocation heap cap or
process-RSS guarantee. Final workload/resource-model selection remains open.

The source-bound process receipts `build/test-results/m4a-hook-resource-before.json`
and `m4a-hook-resource-after.json` interleave five ordinary and five 128 MiB
managed-heap-limited subprocess trials. Before/after are separate compiled source
identities. The ordinary-process medians are:

| Probe | Before µs/call | After µs/call | Before allocated bytes/call | After allocated bytes/call |
| --- | ---: | ---: | ---: | ---: |
| Repeated numeric modifier | 16.726 | 18.295 | 13,904 | 13,944 |
| Nested table exhaustion | 2,920.975 | 605.550 | 252,085 | 36,625 |
| Closure/table exhaustion | 1,910.362 | 1,340.525 | 415,230 | 46,530 |
| Caught-error exhaustion | 1,127.812 | 1,153.438 | 285,383 | 285,423 |
| Fourteen-step array growth | 881.625 | 64.500 | 6,305,550 | 34,118 |
| 250 colliding numeric keys | 742.800 | 848.612 | 44,454 | 44,494 |

The growth case now fails before index 257 instead of completing its growth.
Table/closure cases likewise stop at their new allocation bounds. The equivalent
heap-limited repeated modifier measures 17.929 µs/13,944 bytes; growth rejection
measures 60.987 µs/34,118 bytes. Cold ordinary compilation/invocation measure
31.876/12.910 ms. These samples include fresh invocation state and runtime/JIT
startup where applicable, and are not worst-case latency guarantees. The child
process comparison is a primitive measurement harness, not a production IPC
adapter or proof of full-process memory isolation.

Required formatting/verification and root/Automation/Desktop.Automation Release
builds pass without warnings/errors. Native xUnit passes 2,153 tests with the two
existing platform/audio skips. The foundation receipt
`m4a-hook-resource-foundation.json` passes 2,117 groups and verifies 1,061 compiled
inputs. Coverage accounts for every group; four behavior-schema, 29 content-schema,
20 gameplay-data, eight identity and three coverage-validator tests pass.

The native/WASM receipts `m4a-hook-resource-native-lua.json` and
`m4a-hook-resource-browser-lua.json` pass all 32 shared groups and bind 1,084/1,086
compiled inputs. Exact boundary cases cover module charging, dynamic/upvalue/global
keys, list writes, nested calls and uncaught resource violations through `pcall`.
The complete production-task outcome matches between hosts. Shared WASM checks
maintain the adapter; browser product delivery remains deferred.

Native `m4a-hook-resource-city-desktop.json` passes two checks with an actual
confirmed Library sale followed by `table_index_budget`, retaining gold/sound
and avoiding automatic retries. Its screenshot was inspected.
`m4a-hook-resource-terrain-desktop.json` passes twelve checks over four rounds,
including exact recorded profile-2 custom replay. The nine classic checks in
`m4a-hook-resource-classic-desktop.json` retain the established save digest
`a2051ba957edc8383c9a462494ca9bcb1d895d556abae780e588ca4e51654ec4` and exact replay.
Each desktop receipt verifies 848 compiled inputs. Worker heap/framing checks pass.

Remaining qualification must measure equivalent classic/data/Lua ordinary-game
turns, AI and repeated UI queries with allocation and invocation counts, including
cold setup. Include adversarial repeated collision reads as well as the insertion
probe before choosing final execution budgets and the supported resource model.
Primitive guards and timings alone do not close M4a.

## Ordinary-game workload measurements

`tests/OpenCiv2.RuleHookWorkloads` uses production F05/W02 generation, F06 loading,
native classic text/storage, desktop presentation services, scoped observations,
and F04 command/AI continuations. It authors 7- and 49-city ordinary saves on the
same generated medium map, with seven civilizations, size-eight developed cities,
Warrior garrisons, Engineers and mixed technology knowledge. This is an authored
integration workload, not an original-game capture. The native installation supplies
only RULES, LABELS, CITY and GAME text; CITYPREF is optional and absent here.
No original executable or reconstruction code is an input.

The baseline is the **current built-in typed classic evaluator**, not a historical
inline implementation. Data mode loads equivalent complete classic expressions;
Lua mode replaces all 17 admitted sites with equivalent Boolean/numeric functions.
The runtime/provider are unchanged. A counting wrapper adds dictionary increments
to measured Lua costs. No rule arithmetic or AI algorithm is replaced by the harness.

`build/test-results/m4a-rule-workloads.json` records five interleaved fresh processes
per mode and fixture (30 runs), four full rounds per run, cold loading/initialization,
one cold UI sweep and 100 repeated sweeps. It binds 915 distinct source/reporting
inputs, invoked artifacts, selected text hashes, authored rule text and fixture hashes.
Receipt SHA-256 is `4dd88fb3c29a75d185be2f7fd4afd92680136c320c4a3a321965e4485497262d`.
Every trial/mode has identical exact initial query choices, per-round classic-save
hashes and final RNG checkpoint hash for its fixture. Repeated observations also
preserve the pre-query classic save and RNG checkpoint. These checks complement
the retained-state/replay cases; classic saves alone do not encode every live cache.

Measured medians on this Linux host (milliseconds):

| Cities | Stage | Classic | Data | Lua |
| ---: | --- | ---: | ---: | ---: |
| 7 | Cold load | 498.480 | 481.751 | 531.984 |
| 7 | First UI sweep | 10.671 | 10.299 | 21.952 |
| 7 | Repeated UI sweep | 0.023 | 0.027 | 0.248 |
| 7 | First full round | 101.118 | 100.472 | 104.467 |
| 7 | Later full round | 10.319 | 10.428 | 13.077 |
| 7 | Later round AI continuations | 9.747 | 9.849 | 12.064 |
| 49 | Cold load | 475.034 | 506.376 | 540.137 |
| 49 | First UI sweep | 10.992 | 10.739 | 23.768 |
| 49 | Repeated UI sweep | 0.132 | 0.128 | 1.779 |
| 49 | First full round | 168.500 | 167.405 | 200.876 |
| 49 | Later full round | 37.779 | 38.670 | 64.718 |
| 49 | Later round AI continuations | 34.158 | 35.041 | 57.147 |

Later-round rows pool rounds 1–3 across the five processes; the first round is
separate because it includes additional cold/JIT work. UI sweeps observe the
single-player state and every owned unit's terrain-work and city's production
choices; they do not render frames. AI timing, allocations and hook counts cover
continuations whose starting turn owner is an AI civilization, including their
gameplay children; they do not isolate policy functions. All allocation values
are managed bytes allocated on the simulation thread, not peak heap or RSS.

The 49-city repeated sweep invokes 119 hooks and allocates 1,822,840 bytes, versus
136,470/136,463 for classic/data. Later Lua rounds invoke 1,466–1,470 hooks,
including 1,251–1,255 during measured AI continuations. Their median allocation is
23,042,896 bytes (AI 19,469,400), versus classic/data 2,215,936 (AI 1,702,648).
The 7-city sweep invokes 17 hooks and allocates 261,984 bytes; later rounds invoke
207–210 hooks, with 178–181 in AI continuations. The 49-city fixture reaches 16
sites; neither fixture reaches naval nuclear movement, and the 7-city fixture
does not reach the farmland gate. Their separate correctness cases remain necessary.
These workload samples establish neither maximum-world latency nor an upper bound
for every admitted script.

The additional `m4a-hook-collision-read.json` receipt interleaves five ordinary and
five 128 MiB managed-heap-limited processes. Repeated reads of both ends of a
250-key collision chain fail deterministically at `instruction_budget`, with
ordinary/limited medians 4.811/4.871 ms and 52,406 allocated bytes per call.
Ordinary repeated numeric calls measure 18.851 µs/13,944 bytes; the limited process
measures 18.064 µs/13,944 bytes. Whole primitive batches take 168.406/179.852 ms.
This remains a primitive subprocess comparison, not a production IPC adapter or
total-process memory guarantee. It exposes more CPU work than insertion alone.

Root, Lua and desktop automation formatting/verification and Release builds pass.
Native gameplay xUnit passes 2,153 tests with the two existing skips; Lua xUnit
passes all 32 groups. `m4a-workloads-native-lua.json` and
`m4a-workloads-browser-lua.json` bind 1,084/1,086 compiled inputs and pass all 32
shared groups, including the collision-read regression, with identical complete
production-task outcomes. Eight identity tests, three coverage-validator tests,
Python compilation and current ownership checks pass. Browser product and other
platform qualification remain deferred. Final resource-model/budget selection and
the requirement-by-requirement milestone audit remain open.

## Final desktop qualification

The final audit selects the existing profile-2 in-process implementation and its
deterministic limits without changing the admitted script behavior. The new offline
budget checker verifies the reference thresholds, complete trial sets, current
sources/artifacts and exact classic/data/Lua outcomes. Six negative-input checks
reject missing trials, divergent queries, nonfinite timing, excess UI cost, wrong
primitive outcomes and missing source identity.

Fresh `m4a-final-*` receipts cover 2,117 foundation groups (all 35 M4a groups),
2,153 native xUnit passes with two existing skips, and all 32 native/WASM Lua
groups with matching task outcomes. Nine native desktop receipts contain 83
checks across custom terrain/modifiers, setup replacements, classic and custom
replay, resource-failure presentation, resume, Lua-free custom play and manual
hooks. Separate provider-admission, worker and 40 replay rejection/sequence checks
pass. The established classic save digest remains unchanged.

All 30 final game-workload runs and ten primitive-process runs pass the selected
budgets. The [acceptance audit](m4a-acceptance.md) indexes the exact receipts,
commands and retained limits. Browser delivery, other OS qualification and M5
scenario-specific integration remain separate; M4a desktop has no open exit gate.
