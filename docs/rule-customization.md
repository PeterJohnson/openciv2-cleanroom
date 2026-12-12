# Data driven rules and Lua hooks

The [whole-calculation follow-up](rule-calculations.md) adds optional upkeep,
shared building-content and happiness replacements while retaining C# defaults.
Use that model for new formula customization; this document retains the M4a
declarative requirements and existing numeric-hook contracts.

Status: M4a desktop scope complete, 2026-11-27. See the
[acceptance audit](m4a-acceptance.md), [resource policy](performance/rule-hooks.md)
and historical [work record](m4a-desktop.md). The [implementation plan](implementation-plan.md)
assigns ordinary-game customization to M4a and scenario integration to M5. M4's
[desktop closeout](m4-acceptance.md) remains complete; this work adds extension
points without reopening that milestone or claiming new platform qualification.

Make terrain-action requirements, building dependencies and technology modifiers
configurable through typed definitions. Use optional Lua functions for custom
conditions and numeric operands that those definitions cannot express simply.
C# continues to own world state, significant arithmetic, execution order,
mechanics, authority and continuations. Classic defaults use the same evaluator
as custom data and require no interpreter.

## Scope and delivery

The four slices have a shared implementation in M4a and scenario follow-through
in M5. A Lua function is not inherently a scenario feature: pure rule functions
can customize ordinary games. Scenario authority, events, persistent script state
and effects belong to M5.

| Slice | M4a ordinary games | M5 scenario integration |
| --- | --- | --- |
| 1. Definitions and binding | Versioned content, explicit identities, classic defaults, session selection, structured rejection and rule identity in saves/replay | Scenario package selection and editor validation; explicit script grants and resource capture |
| 2. Terrain and building checks | Replace the selected policy reads in player, queued/direct and AI callers while preserving their distinct gates | Bind scenario-specific conditions and restrictions through the same evaluator and real scenario/editor callers |
| 3. Technology modifiers | Ordered operands at named city and unit calculation sites, with classic-equivalence cases | Expose declared scenario-state inputs and retain custom behavior through scenario load/save and actual event-driven changes |
| 4. Lua pilot and integration | One pure predicate and one numeric modifier; deterministic invocation, errors, limits and measured overhead | Scenario client/effect hooks, event order, private dialogs, explicit continuation state, replay and hotseat routing |

Replacing classic AI scoring, map generation, combat algorithms, arbitrary engine
fields or the entire research-grant pipeline is outside M4a. Existing classic
scenario behavior continues to follow its specifications; new scenario extension
bindings are covered by the [M5 audit](m5-acceptance.md). This design does not change classic file or wire layouts.

## Ownership and execution

| Owner | Proposed responsibility |
| --- | --- |
| Formats | Decode behavior documents and hook descriptors, verify byte hashes, resolve semantic identities and apply explicit format-version mappings |
| Core | Own immutable bound behavior definitions, typed condition/modifier evaluation and named execution sites; preserve the owning operation's live reads and effects |
| Contracts | Publish owned rejection values and bounded hook input/result contracts needed across the optional adapter boundary |
| Session | Select and bind the behavior set, provision hook authority, preserve session lifetime, save/replay identity and operation failure handling |
| Optional Lua adapter | Evaluate declared functions through the pinned managed runtime without accessing mutable engine objects |
| ViewModels and presentation | Render structured rejection reasons and configured rule names through ordinary scoped observations |

Provisional types are `RuleBehaviorDefinitions` for admitted definitions,
`BoundRuleBehaviors` for resolved identities, and `RuleRejection` for a code,
rule identity and typed operands. Hook contracts use bounded owned values; the
composition root injects their implementation. Core does not reference a Lua
package. Keep `OpenCiv2.Automation`'s Contracts-only engine boundary; shared
interpreter infrastructure does not require shared player/rule/scenario dispatch.

A named execution site is a particular policy read inside an existing operation,
such as the fortress command's advance gate or the Colosseum technology bonus.
Its registration declares the owning specification, available inputs, permitted
result type, arithmetic domain and applicable callers. It does not allow content
to invent arbitrary callbacks or execution phases.

Evaluate conditions where their owners currently read them. Bind definitions
once, but read live knowledge, building presence and other state at each reached
site. Do not cache a civilization's eligibility across mutations or snapshot all
conditions at operation entry. Preserve captured operands and later live reads
according to the owning contract. Definition replacement must use the session's
supported content boundary, invalidate bindings and respect pending operations;
there is no implicit mid-operation reload.

## Content format and identities

Extend the existing [gameplay bundle](content/gameplay-format.md), provisionally
as `openciv2-gameplay/2`, with a complete behavior component and an explicit list
of hook descriptors. The current version-1 contract admits only six operand
components and explicitly excludes formulas and scripts. Do not place executable
behavior in its metadata-only `extensions` field.

Retain the bundle's explicit `classic`/`custom` mode, source descriptors,
provenance, contained paths, exact-byte hashes and semantic fingerprints. A
version-1 selection maps explicitly to the bundled classic behavior definitions;
it does not acquire behavior from nearby files. Version 2 selects a complete
behavior document, with no implicit field-level merge. An omitted hook list in
the old format maps to no hooks; the new format declares its list explicitly.

Classic mode requires the trusted default behavior fingerprint and no custom
executable hooks. Custom mode admits changed definitions or functions, even when
a function happens to return classic values. That declaration does not establish
original-peer compatibility. Default data and each execution-site binding need
provenance to the owning repository specification, following the existing ledger
approach without treating implementation snapshots as independent observations.

Resolve semantic IDs using the selected rule/profile mapping. Register any added
canonical identities explicitly; do not infer classic slots from English names,
localized text or array order. Existing native rule IDs may have explicit aliases
to classic identities. Preserve the [rule normalization contract](m1-rule-content.md#identity-and-normalization):
direct advance references, installed building prerequisites and a disabled-advance
walk are different reads. Do not globally follow disabled advances at load time
or reject every technology cycle when the owner admits it.

The following is an illustrative fragment of the proposed behavior document;
these fields are not part of the current schema:

```json
{
  "requirements": {
    "terrain.fortress.technology": {
      "knowsAdvance": "advance.construction"
    },
    "terrain.railroad.technology": {
      "knowsAdvance": "advance.railroad"
    },
    "terrain.farmland.technology": {
      "knowsAdvance": "advance.refrigeration"
    }
  },
  "buildingDependencies": {
    "building.bank": [
      { "hasBuilding": "building.marketplace" },
      { "knowsBuildingPrerequisite": "building.marketplace" }
    ],
    "building.granary": [
      { "not": { "hasActiveWonder": "wonder.pyramids" } }
    ]
  },
  "technologyModifiers": [
    {
      "id": "colosseum.electronics",
      "site": "building.colosseum.technology-content",
      "when": { "knowsAdvance": "advance.electronics" },
      "add": 1
    }
  ]
}
```

Start with a finite condition vocabulary: `all`, `any`, `not`, advance knowledge,
building-prerequisite knowledge, stored building presence, active wonder effect,
raw wonder existence, government, unit role/type and declared location flags.
Validate which predicates and operands each site supports. Bound document size,
condition depth, list length and hook inputs/results. Reject unknown fields,
unresolved identities, unsupported sites and wrong operand types before session
installation. Conditions cannot recursively call arbitrary named requirements.

Lists have declared, significant order and short-circuit evaluation. JSON object
member order has no execution meaning. Store bound references and typed operands
in indexed C# structures; runtime evaluation performs no JSON parsing or string
lookup. Avoid flattening expressions or precomputing conditions in ways that
change reached reads or failure prefixes.

## Terrain action requirements

[W04](algorithms/W04-terrain-work-and-improvements.md) distinguishes player
admission from queued/direct work. Preserve that distinction while replacing
specific hard-coded policy reads in
[TerrainWorkOrders](../src/OpenCiv2.Core/Units/TerrainWorkOrders.cs) and its callers.

| Named requirement | Player command | Completion | AI callers |
| --- | --- | --- | --- |
| Fortress technology | Before the site checks | No added advance check | Replace existing Construction planning checks |
| Airbase technology | Before the site checks | No added advance check | Bind applicable existing planning checks |
| Bridge technology | When the road site has a river, before railroad checks | No added advance check | Replace existing river-road knowledge checks |
| Railroad technology | When Road is already present | Read when choosing the live railroad outcome | Replace existing Railroad planning checks |
| Farmland technology | Existing irrigation on the in-place branch | Read when upgrading irrigation | Replace existing Refrigeration planning checks |
| Worker role and transform type | Preserve the initial role check and later transform type check | Do not add player gates to direct execution | Preserve each caller's own admission |

Road and railroad remain one order. Completion rereads tile state; starting a
job does not freeze its eventual outcome. Irrigation/mining terrain conversion
continues to bypass in-place restrictions, including water checks. Preserve the
specified rejection order and the repeated fortress check. Work progress,
movement expenditure, stack traversal, terrain mutations and map knowledge remain
in their existing mechanics.

Inventory consumers in `CityTerrainGoals`, `TerrainImprovementChoice`,
`TerrainWorkerTactics`, `SettlementTactics` and the session projection/command
paths. Replace corresponding policy reads without applying human menu gates to
AI execution or changing AI scores, scans or ties. Classic ability/tutorial
notices have their own predicates: for example, the farmland completion notice
uses the Supermarket prerequisite while the work gate uses Refrigeration. Keep
those classic bindings distinct; declare any custom notice binding explicitly.

Replace advance-specific rejection enums at the public boundary with semantic
reasons carrying their configured identities. A `requires_advance` rejection
contains the advance reference; a building dependency contains the required
building. Presentation resolves current names. Menu observations and command
execution share this representation but still perform their own live checks.
Expose only facts permitted by the caller's observer scope, including in errors.

## Building dependencies

Preserve [C06 eligibility](algorithms/C06-city-production-and-purchasing.md#build-eligibility)
and the sequence in
[BuildingAvailability](../src/OpenCiv2.Core/City/BuildingAvailability.cs):

1. Delegate wonders to their owning availability operation; otherwise check the
   selected building's own advance prerequisite.
2. With no city supplied, return after that prerequisite. Skip city-specific data
   and hooks rather than evaluating them against a fictitious empty city.
3. Check existing facility presence and ordered location restrictions.
4. Evaluate the selected building's ordered dependencies and exclusions.
5. Apply the existing power-plant and spaceship branches, then return eligibility.

Dependencies test facts, not recursive buildability. Bank checks Marketplace
presence and then knowledge of Marketplace's installed prerequisite. Sewer
System checks Aqueduct presence without inventing the same knowledge check.
Keep stored building presence, active wonder effects and raw wonder locations
as separate predicates.

The first extraction covers building chains, coastal/ocean/hydro conditions and
wonder exclusions. Ordered plant expressions preserve Factory-before-Manufacturing
Plant, the Hydro exception for Nuclear Plant and Solar's exclusion bypass.
Spaceship admission retains its distinct raw Apollo, year/scenario and launch
tests; a full-group check is not an implied building dependency. Existing classic
scenario wonder restrictions remain in force; custom scenario bindings join in M5.

Custom predicates may replace a declared configurable condition. They cannot
bypass Session authority, target lifetime or a separate mandatory engine invariant.
The site registration distinguishes those invariants from replaceable policy.

## Technology modifiers

Attach modifiers to named calculation sites, not a global aggregation pass.
Each site declares its units, signed domain, permitted operations and order.
Initially admit integer additions and site-specific scaling only where the owning
contract defines their arithmetic. Use explicit F01 wrapping, narrowing, rounding
and shifts in C#; do not reinterpret them as Lua floating-point expressions.

| Initial family | Order and integration to preserve |
| --- | --- |
| Colosseum content | Base contribution, then Electronics increment; each stays at its current calculation point |
| Temple content | Mysticism contribution, Ceremonial Burial contribution, then Oracle multiplication |
| Cathedral content | Monotheism gate, Cathedral/Michelangelo queries, then the distinct Communism and Theology operands |
| Barracks upkeep | Difficulty adjustment, Gunpowder increment, Mobile Warfare disabled-reference walk/increment, then the later exemptions |
| Naval movement | Nuclear Power and wonder increments before the existing damage scaling and domain rounding |

[CityHappiness](../src/OpenCiv2.Core/City/CityHappiness.cs) and
[CityEconomy.Trade](../src/OpenCiv2.Core/City/CityEconomy.Trade.cs) share definitions
for building contributions but retain their own execution order, writes and mood
normalization. Reevaluate at each existing site. Do not replace incremental writes
with one precomputed total if that changes a failure prefix. Upkeep payment,
forced building loss and unit damage effects remain outside the modifier evaluator.

The first slice need not externalize every government effect or commodity/AI
formula. Add further named sites only with an owner contract, a concrete consumer
and compatibility cases. New data does not automatically generalize fixed rule
capacities or add new building/advance slots.

## Pure Lua hooks

M4a provides two bounded hook contracts, separate from player commands and the
[scenario access profile](architecture.md#lua-access-profiles):

| Kind | Input | Result |
| --- | --- | --- |
| Requirement | Declared read-only facts at a reached eligibility site | Pass or a structured rejection |
| Modifier | Declared read-only facts at a reached numeric site | A finite integral operand within the site's bounds |

A descriptor identifies the hook, source path/hash, function export, API version,
site, allowed input fields and output domain. Each binding explicitly replaces
one condition/operand or appends at a documented extension point. Do not invoke
both data and Lua accidentally or order multiple hooks by dictionary enumeration.
Use explicit ordered bindings with duplicate/ambiguous binding rejection.

For example, a custom Colosseum technology bonus could use this function:

```lua
return {
    colosseum_technology_bonus = function(ctx)
        if not ctx.owner_knows_electronics then
            return 0
        end
        return math.max(0, math.min(2, math.floor(ctx.city_size / 8)))
    end
}
```

Here the descriptor supplies a bounded city size and knowledge Boolean and admits
results 0 through 2. The surrounding engine site already owns building presence
and the application of the returned operand. The function defines custom behavior;
the classic profile uses its data-defined increment.

Evaluate on the simulation lane at the named boundary, resolving the result
before the owning mechanic continues. Capture only the declared inputs at that
boundary; pass owned values, never a world object or an unrestricted query client.
Hooks cannot issue commands, mutate state, draw
random numbers, read clocks/files/network, display dialogs, yield, or reenter
gameplay. Classic evaluation consumes no new RNG draws. The same input must
produce the same result regardless of menu repaint, observer or prior calls.

Enforce absence of retained mutable globals/upvalues between invocations. A fresh
coroutine alone is insufficient if it shares mutable module state. The pilot must
prove invocation isolation; compiled-code reuse with a fresh environment is an
implementation option only if the pinned runtime supports it. Load-time source
execution must obey the same determinism and resource restrictions. Reusable
library state must not expose a cross-invocation mutation channel.

Validate the entire result before applying that site's effect. Wrong types,
nonintegral/out-of-range numbers, budget exhaustion and script exceptions fault
the reached operation with hook/site diagnostics. Do not silently pass, substitute
a default operand or rerun under another provider. Preserve earlier committed
effects and report whether the owning operation/session can continue under its
normal failure contract. A pure observation failure does not itself mutate state.
Diagnostics shown to players must not disclose hidden hook inputs.

Bound instructions, source, inputs/results and host work. Existing in-process
Lua execution has no per-task heap cap; it is not sufficient to claim isolated
memory budgets. Compare in-process and isolated execution during the pilot before
selecting the supported resource model. Do not route every predicate through the
player task's command/tick protocol. An isolated adapter must avoid blocking the
UI/protocol service on IPC and retain the exact operation boundary while awaiting
a bounded result; host waiting is not a script yield or a new game interleaving.
Keep the optional interpreter and ordinary Lua-free builds separate.

M4a selects in-process numeric profile 2 with fresh invocation state and
deterministic operation limits. The [resource policy](performance/rule-hooks.md)
records the process comparison, scope, selected limits and reference performance
budgets. It makes no per-invocation heap/RSS or wall-clock guarantee. Player-task
process isolation remains a separate adapter.

## Scenario effects and persistence

M5 reuses the bound definitions and pure hook contracts. Scenario packages select
their behavior set explicitly, and editors validate/export that selection and its
resources. Classic import never discovers or executes adjacent Lua files. New
scenario flags or persistent script variables enter predicates only as declared,
owned inputs, evaluated against the correct current scenario revision.

Effect hooks use the separately granted scenario client and actual Session/Core
operations. Define named event stages, nested scheduling, deterministic order,
one-shot publication and failure behavior before exposing them. In particular,
an asynchronous generic "advance acquired" notification cannot replace V03's
ordered grant effects, recursive Great Library grants or retained government
decisions. Any new acquisition-effect extension needs bindings to the exact owning
stages; C# continues to execute grants, upgrades, sales and decisions.

Keep script observations, mutation authority and dialog recipients separate.
Persist explicit scenario variables, event cursors, accepted operations and typed
pending decisions; never VM stacks or closures. Resume accepted effects once,
retain already committed prefixes after cancellation/error, and preserve private
recipients across hotseat handoff. Stateful scenario tasks do not weaken the
stateless rule-hook contract.

M4a ordinary-game saves and replay already need the effective rule identity;
this is not deferred merely because scenario continuations belong to M5. Bind the
selected normalized definitions, resolved identities, hook source hashes, API and
runtime versions, and execution-relevant binding order. Record source receipts
separately from semantic identity. Full saves or hash-bound sidecars/capsules carry
this metadata outside classic reserved bytes. Missing or mismatched required rules
must prevent a claimed custom resume; explicit classic-only recovery is a
different operation and must not silently replace the selected rules.

Distinguish replay of decisions from evaluation of mechanics. Player/scenario task
commands and choices are recorded and replayed without rerunning those producer
scripts. Pure rule hooks are part of mechanics and normally reevaluate from the
same pinned rule set during replay; repeated queries must not change results.
If a later replay format substitutes recorded hook results, it must identify and
validate every invocation and suppress reevaluation explicitly. It cannot apply
both recorded and recomputed effects.

M6 owns original-peer admission and execution authority. Changed behavior or
arbitrary hooks cannot assume unmodified peers can reproduce them. Preserve
classic file interoperability for the supported classic profile; valid classic
bytes alone do not carry a custom continuation's semantics.

## Validation and performance

Use the owning W04, C06, C03/C04, C08 and U02 cases as the compatibility baseline,
then add custom-profile integrations through actual generated/loaded sessions.
Keep specification-derived expectations, implementation regression comparisons
and independent original-game observations distinct.

Required cases include ordered rejection and short-circuiting; terrain conversion
and direct/queued bypasses; changed knowledge/tile state at completion; absent
cities; stored facilities versus active wonders; custom rule identities; disabled
advance walks; signed/wrapping arithmetic; and meaningful failure prefixes.
Verify configured names in menus/messages and corresponding AI gates without
changing classic heuristics. Repeated pure queries must preserve world/RNG state
and leave subsequent turns unchanged.

Lua cases cover isolation attempts through globals, upvalues and library state,
wrong outputs, cancellation/budgets, forbidden capabilities, repeated invocation,
fresh-session isolation and replay. Run shared native/browser task and resource
tests whenever Lua-CSharp automation infrastructure changes. New hook cases must
exercise the chosen native/browser adapter too; existing task tests alone do not
qualify it. Platform deferrals remain explicit in the implementation plan.

Measure classic C# baseline, data-only evaluation and equivalent Lua rules on the
same inputs. Report full-turn and AI workloads, UI eligibility query latency,
allocations and hook counts, including cold setup and repeated calls. Index data
by site/item, avoid whole-world marshalling, and retain a no-hook fast path.
Choose numeric performance/resource budgets from the pilot measurements before
expanding hook coverage; this design makes no measured overhead claim.

## Implementation gates

The [M4a plan](implementation-plan.md#m4a--configurable-rules-and-pure-lua-hooks)
contains four independently reviewable slices. Each must join a real caller and
preserve the completed M4 classic behavior. M4a exits with ordinary-game custom
selection, save/replay identity, classic and custom full-turn checks, a qualified
pure-hook pilot and recorded performance/resource limits.

The [M5 scenario rule slices](implementation-plan.md#scenario-rule-customization)
extend those same four deliverables. M5 additionally requires scenario/editor
resource round trips, persistent scenario inputs, actual event effects, private
branching decisions, interruption/resume, and desktop/browser hotseat isolation.
Update the owning contracts, schema/version details and coverage as each slice
is implemented; the illustrative syntax and provisional type names here do not
by themselves define an installed API.
