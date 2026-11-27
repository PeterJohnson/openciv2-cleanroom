# M4a desktop acceptance audit

Status: complete for desktop, qualified on Linux x64 on 2026-11-27.
The scope is all four M4a slices for
ordinary generated/loaded desktop games, as specified by the
[implementation plan](implementation-plan.md#m4a--configurable-rules-and-pure-lua-hooks)
and [customization design](rule-customization.md). This audit does not replace
the [M4 desktop acceptance](m4-acceptance.md), expand browser/OS qualification,
or absorb M5 scenario/hotseat/effect-hook work.

The review below inspected current implementation and test assertions, not just
test names or historical pass counts. Fresh executions below passed against the
selected resource-policy sources. All desktop M4a exit requirements are met
within the retained scope limits.

## Requirements and evidence

| Requirement | Implementation and decisive checks |
| --- | --- |
| M4a-01 versioned complete definitions, explicit hook descriptors and v1 mapping | `GameplayContent`, `RuleBehaviorContent` and `RuleHookContent` admit complete v2 documents and explicit script sources; v1 selects classic behavior with six component reads and no adjacent discovery. `RuleBehaviorBundleSelection` checks the read count, classic/custom fingerprints and changed bytes. Schema/provenance checks cover all 55 bindings and 210 data leaves. |
| Semantic identity, site/input typing, order and strict admission | `RuleBehaviorBindingAdmission`, `RuleBehaviorDocumentAdmission`, `HookSourceAdmission` and `HookBindingAdmission` reject unresolved/conflicting IDs, unavailable facts, unknown fields, malformed types/intervals, ambiguous bindings and provider mismatches. `RuleBehaviorOrderedLiveEvaluation` checks significant list order, live installed prerequisites, short-circuiting and the distinct disabled-advance walk. |
| Generated/loaded selection, failed installation and fresh-session isolation | `SinglePlayerRuleSelection` uses F05/F06 owners; `SinglePlayerRuleCandidateFailure` compares the active snapshot/RNG after failed candidates and checks a fresh classic game. Desktop setup/load/preset paths pass the explicit selection/provider. The graphical replacement driver exercises cancellation, failed selection, equivalent fresh replacement and return to classic. |
| Ordinary saves, autosaves, captured resources and replay without fallback | `RuleContinuationSourceAdmission`, `RuleContinuationOwnerRoundTrip`, `RuleContinuationReplayAndFailures` and `RuleContinuationReplayCodec` exercise exact sources, rotated custom autosaves, manual save/load, installed-rule mismatch, write/close failure replay and format discrimination. `HookGameplayOwners` adds pinned source/provider identity, missing-provider rejection and exact hook-aware save/replay. Native captured replay removes the original input paths before reconstruction. |
| M4a-02 terrain requirements through commands, queued/direct completion and AI | `TerrainWorkOrders` reads named requirements; `CityTerrainGoals`, `TerrainImprovementChoice`, `TerrainWorkerTactics` and `SettlementTactics` replace corresponding existing policy reads. `TerrainBehaviorPlayerRequirements` changes every declared player gate. `TerrainBehaviorCompletionAndBypasses` checks changed live technology, direct/queued bypasses and terrain conversion. `TerrainBehaviorAiCallers` invokes actual A03 policies and checks their selected orders/goals. |
| Building location/dependency/wonder policies with original ordering | `BuildingAvailability` retains mandatory own prerequisite/presence, no-city return and spaceship/wonder branches. `BuildingBehaviorClassicDefaults` compares typed defaults with bound JSON. `BuildingBehaviorLiveRequirements` checks nonrecursive dependencies, live installed prerequisites, custom location/plant expressions and mandatory branches. Existing C06 cases retain ordered plant exceptions and active/raw wonder distinctions. `BuildingBehaviorProductionCallers` exercises menus, commands, A02 choice and transferred-city repair. |
| Configured rejection names, explicit notices and observer-safe diagnostics | `RuleRejectionPresentation` resolves current installed names. `TerrainBehaviorProjectionAndMessages`, `BuildingBehaviorRejections` and `BuildingBehaviorProjectionMessages` compare menu/command reasons, stale/foreign target rejection and unchanged state/RNG. `TerrainBehaviorResearchNotice` preserves the independent installed Supermarket-prerequisite notice. Native terrain/building UI checks confirm displayed reasons and admission. |
| M4a-03 ordered city, upkeep and naval operands | `CityEconomy.Trade`, `CityHappiness`, `BuildingMaintenance` and `UnitMovement` consume indexed operands at their existing calculation points. `ModifierBehaviorCityContent` checks every content modifier and live facts; `ModifierBehaviorCityFailurePrefixes` checks incremental writes and signed overflow. Upkeep tests retain difficulty/disabled-walk/later exemption/payment/loss order. Naval tests retain detached-unit input, damage/domain rounding, zero short circuit and wrapping. |
| Custom modifiers in actual owner turns and AI consumers | `ModifierBehaviorAiCallers` invokes A02 city production and A05 transport retasking. `ModifierBehaviorOwnerTurns` runs a developed city and ship through F06/F04, two rounds, custom save/load and exact replay, contrasting classic movement. Native upkeep checks display the selected Barracks value. `BuildingBehaviorOwnerTurn` and `TerrainBehaviorOwnerTurnReplay` similarly exercise full owners and exact custom continuations. |
| M4a-04 actual pure predicate/numeric hook, owned input and validated output | `RuleHookBindings` marshals declared Boolean/int32 fields, indexes bindings by site and validates provider results. `HookGameplayMechanics` invokes actual Fortress/Colosseum mechanics, changed live facts and failure prefixes; an invalid displaced expression proves the replaced data operand is not also evaluated. The same owner checks execute with real Lua in shared native/WASM groups. |
| No retained script state, forbidden authority, deterministic limits and failures | `LuaRuleHook` recreates execution state and exposes only the bounded numeric library. Shared `RuleHookCases` check globals/upvalues/library isolation, declared/read-only owned input, absent host/RNG/dialog/yield/reentry capabilities, result types/ranges, source/prototype limits, cancellation, recursion/tail calls, protected errors, allocation boundaries, array growth and colliding-key reads. The [resource policy](performance/rule-hooks.md) selects profile 2 with explicit operation limits and reference budgets. |
| Query/replay determinism, no fallback/retry and preserved committed effects | `HookGameplayOwners` checks repeat reads and exact continuation/replay snapshots/RNG. `RuleHookFailureCases` checks admission and pure-query faults, confirmed Library-sale removal/gold/sound, later stopped-owner behavior and exact failure replay. `SessionPanel` clears stale observations; desktop city failures close the calculation rather than automatically retrying it. Native fault checks exercise actual controls and resource failure diagnostics. |
| Measured baseline/data/Lua full-turn, AI and UI costs | `RuleHookWorkloads` composes production native game services; the driver requires matching exact query choices, every round save and final RNG checkpoint in 30 fresh-process runs. It records cold/warm stages, simulation-thread allocations, per-site counts and separate AI continuation counts. The primitive process comparison includes 128 MiB managed-heap-limited execution and collision-read stress. `check_rule_hook_budgets.py` verifies complete current reports, equivalence and the selected numeric targets. |
| Optional scripting and explicit platform scope | The ordinary desktop and Core dependency graphs contain no Lua package; the optional launcher alone installs the provider. Native admission checks reject hooks without a provider and keep compile diagnostics safe. Data-only/ordinary desktop execution and classic save regression remain required. Shared native/WASM adapter evidence is distinct from browser product delivery. |

The assertion sources are in
[RuleBehaviorCases](../tests/OpenCiv2.FoundationCases/RuleBehaviorCases.cs),
[SinglePlayerRuleCases](../tests/OpenCiv2.FoundationCases/SinglePlayerRuleCases.cs),
[RuleContinuationCases](../tests/OpenCiv2.FoundationCases/RuleContinuationCases.cs),
[TerrainBehaviorCases](../tests/OpenCiv2.FoundationCases/TerrainBehaviorCases.cs),
[BuildingBehaviorCases](../tests/OpenCiv2.FoundationCases/BuildingBehaviorCases.cs),
[ModifierBehaviorCases](../tests/OpenCiv2.FoundationCases/ModifierBehaviorCases.cs),
[RuleHookGameplayCases](../tests/OpenCiv2.FoundationCases/RuleHookGameplayCases.cs),
[RuleHookFailureCases](../tests/OpenCiv2.FoundationCases/RuleHookFailureCases.cs) and
[shared Lua cases](../tests/OpenCiv2.AutomationCases/RuleHookCases.cs).
These are specification-derived expectations and implementation integration/replay
regressions. They do not claim new independent original-game observations.

## Final execution receipts

Receipts are local generated artifacts under `build/test-results/`; the commands
and drivers are documented in [BUILDING](BUILDING.md), the
[testing guide](testing/README.md) and the [desktop work record](m4a-desktop.md).
Qualification used SDK 11.0.100/runtime 11.0.0 on Linux x64, with the host and
measurement interpretation recorded in the [resource policy](performance/rule-hooks.md).

| Check | Final evidence and result |
| --- | --- |
| Format, verification and Release builds | `m4a-final-{format,verify,build}-{root,lua,desktop}.log`: root and both affected optional solutions pass. `m4a-final-browser-publish.log`: shared adapter publish passes. Builds report zero warnings/errors. |
| Native xUnit | `m4a-final-xunit.log`: 2,153 passes and two existing skips. `m4a-final-lua-xunit.log`: 32 passes. |
| Foundation owner contracts | `m4a-final-foundation.json` and `m4a-final-foundation-identity.json`: all 2,117 groups, including all 35 M4a groups, pass with 1,061 compiled inputs verified. |
| Shared Lua/task/resource contracts | `m4a-final-native-lua.json` and `m4a-final-browser-lua.json`: all 32 groups pass; 1,084/1,086 compiled inputs verified. `m4a-final-lua-compare.log`: group and complete production-task outcomes match. This is adapter maintenance, not browser product qualification. |
| Isolated player-task worker regression | `m4a-final-worker.log`: replies, instruction/heap limits, framing and heap admission pass. |
| Schemas, data and test metadata | Four behavior/schema/provenance, 29 content-schema, 20 gameplay-data, eight identity and three coverage-validator tests pass. Current coverage validation accounts for 245 families and all 2,117 shared groups. |
| Native graphical flows | The nine receipts below contain 83 checks; every individual driver exits successfully. All receipts were independently revalidated against current compiled inputs and invoked artifacts. |
| Provider admission | `m4a-final-admission-driver.log`: missing provider, sanitized compile failure and the ordinary desktop's Lua-free dependency graph pass. |
| Captured replay admission | Fresh terrain and setup recordings pass 24 rejection/output checks and 16 three-owner replacement-sequence checks. |
| Full native workloads | `m4a-final-rule-workloads.json`: 30 runs, five trials per classic/data/Lua mode for each 7-/49-city fixture; exact queries, round saves and final RNG match. |
| Primitive/process comparison | `m4a-final-hook-resources.json`: five ordinary and five 128 MiB managed-heap-limited process runs, including collision-read stress. |
| Selected budgets | `m4a-final-budgets.log`: complete current source/artifact identities, exact cross-mode outcomes and every reference budget pass. `m4a-final-budget-negative.log`: six damaged-input checks reject missing trials, divergent queries, nonfinite timing, excess UI cost, wrong primitive outcomes and missing source identity. Original receipts remain unchanged. |

The native graphical receipts use the prefix `m4a-final-` and suffix
`-desktop.json`:

| Receipt stem | Checks | Exercised flow |
| --- | ---: | --- |
| `terrain` | 12 | Custom terrain menu/denial, queued fortress completion, four rounds and exact captured replay |
| `modifier` | 9 | Loaded city Barracks upkeep of six, two rounds and exact custom replay |
| `setup` | 13 | Wizard selection, cancellation/failed candidate, fresh custom replacement, return to classic and three-owner recorded replay |
| `classic` | 9 | Classic two-round play and exact replay, retaining the established save digest |
| `failure` | 2 | Confirmed Library sale followed by `table_index_budget`; committed gold/sound retained, failed city calculation closed without automatic retry |
| `regular` | 8 | Ordinary Lua-free desktop through two rounds |
| `resume` | 7 | Manual custom capsule load without the external bundle, then two rounds |
| `data` | 11 | Custom data-only terrain on the ordinary Lua-free desktop through four rounds |
| `manual` | 12 | Manual pure hooks without a player task through four rounds |

The ordinary `regular`/`data` receipts verify 829 compiled inputs; the seven
optional-host receipts verify 848. Captured images were also inspected for
configured upkeep, the terrain work menu and the closed failed city calculation.
The graphical batch wrapper returned 143 after every individual driver reported
success; independent receipt validation confirmed all nine completed results and
their current identities, and no test process remained running.

The classic save SHA-256 remains
`a2051ba957edc8383c9a462494ca9bcb1d895d556abae780e588ca4e51654ec4`.
The fresh classic replay capsule SHA-256 is
`93ae39ae39f797a07a1289b3982349f7db0677eeb4f0fd9a68c94554aa1edf5e`.
These are implementation regression identities, not independent original-game
compatibility observations.

Recheck the measured policy with:

```sh
python3 tools/dotnet/check_rule_hook_budgets.py \
  build/test-results/m4a-final-rule-workloads.json \
  build/test-results/m4a-final-hook-resources.json
```

## Retained scope limits

- M5 owns scenario-specific conditions/state, editor selection, effect hooks,
  acquisition-event continuations, persistence of script variables, private
  dialogs and hotseat integration. Ordinary custom continuation support is
  implemented here; it is not deferred to M5.
- M6 owns original-peer admission for changed behavior. Custom classic-format
  bytes alone do not declare compatible custom continuation semantics.
- Numeric profile 2 bounds admitted operations. It provides no per-hook heap/RSS
  cap, universal latency guarantee or production IPC isolation. The reference
  performance budgets cover the declared authored scripts and worlds.
- The workload fixture reaches 16 of 17 hook sites; naval movement has separate
  correctness/owner/AI tests. No maximum-world or every-script performance claim
  follows from the 7-/49-city samples.
- Browser delivery and cross-platform qualification remain deferred, including
  the existing M2/M3/M4 platform, renderer, input/media and accessibility gates.
  Shared WASM checks maintain the Lua adapter and do not erase those gates.
