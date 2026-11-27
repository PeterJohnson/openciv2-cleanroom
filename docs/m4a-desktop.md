# M4a desktop work record

M4a is active for desktop only. Preserve all four slices of the
[implementation plan](implementation-plan.md#m4a--configurable-rules-and-pure-lua-hooks)
and [customization design](rule-customization.md). Browser delivery and
cross-platform qualification are deferred. Required shared Lua adapter maintenance
checks remain distinct from delivery qualification; record any new platform gap.
No milestone exit gate is satisfied merely by defining types or passing leaf tests.

| Slice | Current evidence | Required work still open |
| --- | --- | --- |
| M4a-01 definitions/binding | Complete classic behavior data, finite typed sites, strict explicit version-2 loading, version-1 classic mapping, resolved references, ordered evaluator, rejection values, source/hash ledger and admission cases | Actual generated/loaded selection, failed-install/fresh-session isolation, save/sidecar/replay metadata and explicit hook descriptors/provider identity |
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
