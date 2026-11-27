# M4a desktop work record

M4a is active for desktop only. Preserve all four slices of the
[implementation plan](implementation-plan.md#m4a--configurable-rules-and-pure-lua-hooks)
and [customization design](rule-customization.md). Browser delivery and
cross-platform qualification are deferred. Required shared Lua adapter maintenance
checks remain distinct from delivery qualification; record any new platform gap.
No milestone exit gate is satisfied merely by defining types or passing leaf tests.

| Slice | Current evidence | Required work still open |
| --- | --- | --- |
| M4a-01 definitions/binding | Complete classic behavior data, strict explicit version-2 loading, version-1 classic mapping, resolved references, ordered evaluator, rejection values, source/hash ledger; generated/loaded owner binding and effective rule identity in replay version 4 | Desktop selection UI/capture, ordinary save continuation metadata, explicit hook descriptors/provider identity and full continuation qualification |
| M4a-02 requirements | Data records preserve W04 and C06 policy distinctions; evaluator exercises live facts and short-circuit reads | Migrate player/menu, direct/queued completion and corresponding AI consumers; configured messages and notices; real custom caller integrations |
| M4a-03 modifiers | Named operands cover the declared building-content, upkeep and naval families; direct/installed/disabled-walk references remain distinct | Migrate significant reads/writes/arithmetic in each city/unit/AI owner and test custom full turns and failure prefixes |
| M4a-04 pure Lua | No executable hooks admitted yet; reached custom hooks must never silently fall back | Predicate/numeric pilot, owned inputs, stateless isolation, deterministic errors/replay, measured baseline/data/Lua workloads and selected resource budgets; adapter qualification |

The initial content API is documented in [rule-behaviors-format](content/rule-behaviors-format.md).
It is an implementation foundation, not a custom desktop launch profile. No custom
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
