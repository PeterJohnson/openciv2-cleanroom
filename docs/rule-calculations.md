# Optional whole-calculation rules

C# remains the default implementation. Gameplay bundle format 3 adds optional
Lua replacements for `building.upkeep`, `city.building-content`, and
`city.happiness`. Building dependencies and terrain requirements retain their
declarative condition model. Existing numeric hooks remain supported inside the
built-in calculations. No selection means direct C# execution without allocating
a Lua invocation context or captured delegates.

This follows the M4a numeric pilot. Its larger calculation profile is a separate
contract; M4a's earlier workload receipts do not qualify it. Shared tests cover
real upkeep/mood/tax consumers, ordinary continuation/replay and the guarded
native/browser adapters. Large-game performance and product/platform acceptance
retain their separately recorded scope.

## Content and authoring

A format-3 manifest contains all format-2 fields, including `hooks` (possibly
empty), plus a required `calculations` array. Each site may be selected once.
Scripts require custom mode and an explicit calculation provider. Example entry
(replace the hash with the exact source SHA-256):

```json
{
  "id": "population-upkeep",
  "site": "building.upkeep",
  "api": "openciv2-rule-calculations/1",
  "profile": "openciv2-calculation-lua/1",
  "path": "city-rules.lua",
  "sha256": "<64 lowercase hexadecimal digits>",
  "export": "upkeep",
  "binding": "replace",
  "facts": []
}
```

```lua
return {
    upkeep = function(ctx, builtin)
        return math.max(0, ctx.base_upkeep + math.floor(ctx.city_size / 8))
    end
}
```

The export receives a read-only context and a `builtin()` function. Its result is
authoritative: classic increments and exemptions are not reapplied afterward.
To adjust the built-in explicitly, use `builtin() + math.floor(ctx.city_size / 8)`.
`builtin()` bypasses only the current replacement and may be called once. It keeps
selected subordinate rules: upkeep uses existing numeric modifiers; happiness
uses a selected shared building-content calculation. The dependency direction is
happiness → content → numeric operands, or upkeep → numeric operands. Scripts
cannot dispatch arbitrary rules. Failure never retries or substitutes C# output.

The [format-3 schema](content/schemas/gameplay-v3.schema.json) describes the
manifest. Exact script bytes use the existing resolver, hash checks and archive.
Version-3 game-rule identity includes resolved calculation bindings and provider
identity. Ordinary continuation/replay carries that identity and source archive.
Games without selected calculations retain identity format 1 or 2 as appropriate.
This does not extend classic save/wire layouts or enable scenario effects.

## Inputs and results

Common fields: `city_size`, `city_id`, `owner`, `government`, `difficulty`, `turn`,
`city_count`, `human`, `large_map`. IDs are current engine numeric identities.
Prefer semantic facts for content references:

```json
{"name":"has_temple","fact":{"hasBuilding":"building.temple"}}
```

Up to 32 named Boolean facts may use the existing leaf grammar: advance knowledge
(including enabled-reference walks), buildings/prerequisites, effective wonders,
wonder existence, government, location flags, or constants. Unit-role/type facts
are unavailable. Names cannot collide with each other or intrinsic fields.
References bind once; values are read lazily and live, including after `builtin()`.

| Site | Extra fields | Required result |
| --- | --- | --- |
| `building.upkeep` | `building_id`, `base_upkeep` | One signed-32 integer |
| `city.building-content` | None | Signed-32 `facilities` and `wonders` table fields |
| `city.happiness` | `luxury`, `unassigned`, `aggressive_units`, `home_attack_units`, `martial_law`, `military_garrison`, `unhappiness_city_size`, `unhappiness_empire_size` | Complete mood table below |

Upkeep receives the actual city. Payment, advisor totals, rate previews and city
information use that quote. Owner-only quotes reject a selected city formula.
Payment order, Anarchy's skipped maintenance pass, treasury writes, forced loss,
credits and notices stay in C#. Negative signed quotes credit gold; authors can
explicitly clamp formulas that exclude subsidies.

Building content supplies two complete stage totals, including presence and
advance/wonder gates. `facilities` applies before military effects; `wonders`
applies in the final wonder stage. Authors can derive either total from any
admitted facts. C03 uses their sum for Fundamentalism income and government
scoring; C04 retains its normalization between stages. Explicit `builtin()` reads
Temple/Colosseum/Cathedral/Bach in that order, aggregating the first three into
`facilities` and Bach into `wonders`. Unselected C03/C04 paths retain their
original distinct query/write orders.

Happiness returns signed-32 `happy`, `unhappy`, `excess_unhappy`, `martial_law`,
and `history_happy`, `history_unhappy`, `history_excess`: tables indexed 1–5 with
integer values 0–255. Every required field is validated before replacement output
is published. The script owns normalization and histories. `builtin()` returns
these fields in owned, editable tables. Replacing happiness alone changes mood;
select shared building content when a contribution must also change income.
Later disorder, celebration and government transitions stay in their C# owners.

Lua uses the pinned interpreter's double arithmetic; results must be finite,
integral and in range. C# built-ins retain F01 intermediate wrapping/rounding.
Custom expressions do not automatically inherit these integer semantics. A Lua
port claiming classic equivalence needs arithmetic and behavior qualification.

## Effects and errors

Scripts have no commands, random source, dialogs, yields, filesystem, network,
clock or world references. Outputs reach only the owning calculation's fields.
Some allowed operations nevertheless have existing engine effects: built-in
happiness retains its incremental stage writes even if the script later fails;
reading `military_garrison` uses real stack traversal and its malformed-stack
repair. An unused field is never evaluated. These are not arbitrary pure
snapshots, and failure does not invent rollback. A failed later upkeep quote
preserves earlier payments. Invalid replacement outputs never partially publish.
Host/script errors expose sanitized hook/site/code information. `pcall` cannot
suppress a failed capability or resource bound to produce a successful result.

## Calculation profile 1

Only compiled prototypes are reused. Every call gets fresh VM, environment,
globals, upvalues, inputs and libraries. The shared guarded runtime leaves numeric
profile 2's limits intact and gives calculations these limits:

| Resource | Limit |
| --- | ---: |
| UTF-8 source / tokens | 16,384 bytes / 2,048 |
| Nesting / stack slots / bytecode per function | 16 / 64 / 4,096 |
| Executed instructions / calls / depth | 32,768 / 128 / 32 |
| Current intrinsic plus declared fields | At most 49 |
| Explicit built-in calls | 1 |
| Script tables / closures / writes | 64 / 128 / 256 |
| Literal array/hash capacity / maximum positive integral table index | 64 / 256 |

The 128-call bound also stops the pinned interpreter's tail-call host-frame
retention before its platform-dependent stack limit; larger source/instruction
budgets do not increase that bound.

Libraries remain `assert`, `error`, `pcall` and math `abs`, `ceil`, `floor`, `min`,
`max`; concatenation and varargs remain excluded. Every instruction/call is
checked, including module execution. Built-in result tables are bounded host
allocations additional to script table counts. Subordinate hooks have their own
budgets and a finite, nonrecursive dependency graph. Engine scans are bounded by
admitted entity limits, not Lua instruction counts. These operation bounds are
not a heap quota or wall-clock deadline. Compiler/runtime/host operations remain
trusted.

## Validation and measured overhead

The extension passes the native regression suite (2,155 tests, two existing
platform/opt-in skips), all 35 shared native/browser automation groups, schema
checks and formatting verification. The shared cases cover complete replacement
without evaluating C#, explicit delegation across all seven governments,
city-dependent quotes and all consumers, shared mood/tax content, continuation
and replay, lazy inputs, isolation, resource failures and partial-effect rules.
An allocation check also covers repeated unselected C# happiness calculations.

The workload runner's `--calculations` fixture selects all three sites with
`return builtin()`. Five fresh processes per mode and city count each run four
rounds. The table pools rounds 1–3 (15 warm-round samples per cell); round 0 and
load timings remain in the receipt. Times are native Linux measurements on this
machine, not browser or product/platform performance qualification.

| Cities | C# median | Data-only median | Lua delegation median | Lua calls/round | C# / Lua allocated bytes, median |
| --- | ---: | ---: | ---: | ---: | ---: |
| 7 | 9.98 ms | 10.02 ms | 11.04 ms | 49 | 454,904 / 1,230,728 |
| 49 | 37.32 ms | 37.69 ms | 42.00 ms | 337 | 2,215,936 / 7,563,280 |

Every mode produced identical save bytes, query results and RNG state. The
49-city fixture adds about 4.68 ms (13%) and 5.35 MB of managed allocations per
warm round. This measures dispatch, context/result handling and C# delegation;
it does not measure a whole algorithm ported to Lua. Fresh per-call VMs are the
current isolation tradeoff; profile real custom formulas before adding hotter
sites. The existing numeric-hook workload/resource budgets also still pass
after the shared-runtime refactor.

Local generated receipts are `build/test-results/calculations-native.json`,
`calculations-browser.json`, `calculations-coarse-workloads.json`,
`calculations-numeric-workloads.json` and `calculations-numeric-resources.json`.
The workload and primitive-resource commands are documented in
[BUILDING](BUILDING.md); these extension receipts do not replace the historical
M4a acceptance record.

## Further candidates

Consider complete formulas for research costs, purchase prices, caravan rewards,
corruption/waste, production/pollution, support, movement allowance and combat
strength. Audit all consumers and side effects before adding a boundary. Tile
yields and AI evaluation need call-count profiling and possible batching. Shared
mechanics make AI choices legal; novel mechanics may also need valuation hooks.
Keep condition trees and simple numeric data where readable; do not automatically
expand the list of advance-specific operand sites for new formulas.
