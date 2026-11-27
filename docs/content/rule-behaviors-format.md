# Ordinary-game behavior definitions

The portable loader, identity binder and pure evaluator are implemented.
Generated/loaded owners bind selections,
rule continuations retain sources/identity, and replay rejects mismatches. Desktop
selection/capture is implemented, and C06/W04 callers consume selected policies.
City/upkeep/naval modifiers are integrated. Explicit hook sources, optional provider
binding and hook-aware owner save/replay are implemented. Desktop provider wiring includes manual play, player automation and captured replay.
Command/observation failure qualification and native workload measurements are
complete. The supported execution model and reference budgets are defined in
[the resource policy](../performance/rule-hooks.md). Milestone and platform
qualification are recorded separately in [the acceptance audit](../m4a-acceptance.md).

`openciv2-gameplay/2` retains the six complete operand components, mode, identity,
provenance and source rules of [version 1](gameplay-format.md). It additionally
requires `behaviors: {path,sha256}` and an explicit `hooks` array. Loading captures
declared sources without executing them; installing nonempty hooks requires an
explicit matching provider on the generated/loaded session services. The behavior component must
have a distinct contained path and backing identity, and its exact bytes must
match the descriptor. No adjacent-file discovery or field-level merge occurs.
Version 1 explicitly selects the bundled classic behavior definitions and no hooks,
without requesting a behavior file from its resolver.

## Explicit pure-hook bindings

The hook array contains at most 17 entries, one per named requirement or modifier
site listed below. IDs and site bindings are unique. Each entry replaces exactly one
condition/operand; its displaced data expression is not read. List order is
retained in identity. A descriptor has exactly these fields:

```json
{
  "id": "fortress-gate",
  "site": "terrain.fortress.technology",
  "api": "openciv2-rule-hooks/1",
  "profile": "openciv2-numeric-lua-pilot/2",
  "path": "rules.lua",
  "sha256": "<exact source SHA-256>",
  "export": "fortress",
  "binding": "replace",
  "inputs": [{"name": "known", "fact": {"knowsAdvance": "advance.radio"}}],
  "output": {"kind": "boolean", "minimum": 0, "maximum": 1}
}
```

For this descriptor the module can return
`{fortress=function(ctx) return ctx.known end}`. Source must be UTF-8 and at most
4,096 bytes. Multiple exports may share one explicitly declared path/hash; that
source is retained once. Conflicting hashes, backing-file aliases and paths shared
with non-script components fail. Nonempty hooks always require custom mode.

Inputs are an ordered list of at most 16 uniquely named Lua identifiers. Each
declares either one Boolean `fact` (a Boolean constant or one of the leaf
operators below) or `integer: "city-size"`. Binding resolves semantic references
against installed rule definitions and applies the existing per-site input
restrictions. City size is available only at city-content/technology sites.
Composite data expressions are not hook input declarations. Captured values are
owned Boolean/int32 primitives; reading an undeclared field or writing the input
table faults. Numeric sites require `kind: "integer"` and an ordered signed-int32
output interval. Boolean sites require the exact 0…1 domain. A failed requirement
returns a structured `rule_hook` rejection with the public hook identity.

The optional `LuaRuleHookCompiler` pins API/profile, Lua-CSharp 0.5.8, SDK/runtime
and compiled Base/Contracts/Automation sources. Installed bindings stay outside
published rule snapshots. Games with hooks use `openciv2-game-rules/2`, adding
`HookBindingsSha256` and `HookProviderSha256`; data-only games retain format 1
and its encoding. Rule capsules carry exact Lua sources, and candidate load and
replay reject provider/source/binding mismatches. No VM state is saved or reused.
The current profile's measured scope is recorded in
[the M4a work record](../m4a-desktop.md), with its supported execution model and
reference budgets in [the resource policy](../performance/rule-hooks.md).

Numeric pilot profile 2 retains the source/token/nesting limits (4,096 UTF-8 bytes,
256 tokens, depth 16), 16 input fields, 64 stack slots per function and a capacity
of 64 for each literal's array/hash part. One invocation, including module execution and nested calls,
admits 8,192 instructions, 128 calls, depth 32, 64 table creations, 128 closure
creations and 256 table writes. List initialization charges each written value.
Positive integral table keys must be at most 256; negative and fractional hash
keys remain available. These are deterministic execution limits, not heap/RSS
measurements. Violations abort before the allocating/writing instruction with
`table_budget`, `closure_budget`, `table_write_budget` or `table_index_budget`.
`pcall` cannot catch, reset or bypass resource failures. The host's private input
and library tables and the module's host-created closure are fixed-size and
excluded from script allocation counts.

The profile version changes because the earlier pilot admitted array growth that
its instruction budget did not adequately bound. Profile 1 is rejected explicitly;
old hook saves/replays cannot silently adopt the new resource semantics. Data-only
content and its identity remain unchanged. Full-game workload measurements and
the selected in-process model are documented in the resource policy. No per-hook
heap cap is claimed.

## Data-defined conditions and operands

`openciv2-rule-behaviors/1` requires three complete collections:

- `requirements`: the eight named sites in `RuleBehaviorSites.Requirements`.
- `buildings`: exactly one record for each ordinary production identity 1…38,
  with `building`, `location`, `dependencies` and `plant`. Wonders are excluded.
  Binding detects duplicate aliases for the same identity and missing identities.
- `modifiers`: the nine named sites in `RuleBehaviorSites.Modifiers`, each with
  `when`, signed-32-bit `then` and `otherwise` operands. The owning mechanic will
  apply its arithmetic; this document supplies operands, not a new arithmetic law.

A condition is a Boolean or an object containing exactly one operator. `all` and
`any` contain 1…32 ordered conditions; `not` contains one condition. Leaf operators
are `knowsAdvance`, `knowsBuildingPrerequisite`, `hasBuilding`, `hasActiveWonder`,
`wonderExists`, `government`, `unitRole`, `unitType`, `locationFlag`, and
`knowsEnabledAdvance`. Leaves take semantic identities. `all`/`any` short-circuit
in authored order, including read failures. Objects have no significant member
order. Conditions cannot call another named requirement.

Documents are capped at 256 KiB, 2,048 condition nodes and condition depth eight;
the shared strict JSON parser also enforces its ordinary nesting limit. Unknown
fields/operators, nonintegral numbers and unsupported formats fail explicitly.
Root `extensions` remains metadata only and is excluded from the semantic digest.

Binding resolves selected native rule IDs and an explicit canonical profile.
Canonical names cannot be assigned to conflicting slots; localized display names
are never identity inputs. Direct advance knowledge, a building's live installed
prerequisite, stored facility presence, active wonder effect and raw wonder
existence are distinct operations. Only the Barracks Mobile Warfare site admits
a disabled-first-prerequisite walk; cycles fail when reached. City facts are not
available at terrain/owner-only sites, and unit facts require a unit site. A
missing required context is an error, never a fictitious empty city/unit.

`RuleRejection` carries a semantic reason, configured identity and typed resolved
reference, without hidden observed values. Ordered conjunction failures preserve
the first reached reason. Simple building/active-wonder/raw-wonder exclusions
carry their configured references; failed disjunctions and other negations retain
a generic condition failure. Session resolves current installed display names for owned
terrain/production menus, command results and recipient-scoped notices. Foreign
and stale unit/city targets reject before evaluation. Commands recheck live availability.

The behavior fingerprint is SHA-256 of canonical ASCII JSON with sorted object
keys, normalized integral tokens, preserved arrays and no root extensions. The
version-2 effective-value envelope retains the six component values, changes its
format to `openciv2-gameplay-values/2`, and includes `behaviors` as that fingerprint.
Version 1 retains its existing six-component digest and publishes the explicit
classic `BehaviorSha256` separately. Ordinary owners bind before rule installation
and publish both values in `GameRuleIdentity`, together with resolved-binding and
normalized installed-table fingerprints. Replay format 4 pins the complete identity.
Custom [save continuations](rule-continuation-format.md) retain the exact selected
source archive and verify installed identity before gameplay. Desktop setup and
CLI selection use these same bindings; explicit replay profiles capture all
declared sources. See the [desktop work record](../m4a-desktop.md).
Classic mode requires both trusted baselines. Custom mode remains explicit even
when its values happen to match classic defaults.

The [default data](../../data/gameplay/classic-mge-5.4.0f/behaviors.json) is covered
by the [provenance ledger](rule-behavior-defaults.json). It pins six specifications,
55 ordered site/building bindings and all 210 data leaves. The validator checks
source sections, byte/semantic hashes and the runtime trust pin. Core's typed
`ClassicRuleBehaviors` data is generated from that JSON and the binder's explicit
canonical IDs with `python tools/generate_rule_behaviors.py`. Low-level unselected
rule tables use this immutable default; ordinary owners always install their
explicitly bound selection. The validator rejects stale generated data, and a
shared case compares it with the real content binder. Runtime evaluation performs
no JSON parsing.

C06 building availability now consumes its selected location, dependency and
plant conditions through the shared evaluator. The own prerequisite, no-city
return, stored presence and separate wonder/spaceship rules retain their owning
order. Production menus, player commands, A02 and transferred-city repair share
that availability path. An optional explanation path preserves the same evaluation
order and returns configured references without allocating rejection objects in
AI's boolean path. `CityProductionChoices.Unavailable` keeps denied nonunit items
separate from eligible choices. Ordinary production commands retain the actual
opening evaluation's rejection, after their existing calculation/advice prefix,
and the desktop city Production tab displays current reasons.

W04 player gates consume the bound worker, transform and advance requirements
in their existing order. Direct/queued work retains its separate admission and
conversion bypasses; road and farmland completion reread live policy. Matching
A03 policy reads use the same definitions with their current candidate/path/city
location, preserving scans, scores, roles and ties. V03 farmland tutorial notices
still use the installed Supermarket prerequisite independently.

C03 and C04 read the six content operands independently at their original sites.
Temple additions precede its Oracle factor; Colosseum retains its base three;
Cathedral retains its separate technology gate and stored/active facility checks.
C08 reads the two Barracks increments after difficulty adjustment and before
exemptions/payment. The Mobile Warfare condition retains its disabled first-edge
walk and sentinel behavior. U02 treats the naval operand as a signed count of
road-movement units, before wonder increments and damage rounding. A detached
unit query supplies its actual type rather than inventing a slot; role/type facts
remain unavailable at owner-only sites. All custom arithmetic uses the owning
signed-32-bit wrapping, narrowing and normalization. No subtotal is cached between
C03/C04, and a failed later read preserves earlier writes.

Validate with:

```sh
python tools/check_rule_behaviors.py
python tools/check_content_schemas.py
python -m unittest discover -s tests -p 'test_rule_behaviors.py'
```

These checks establish declared data provenance and admission, not original-game
observations or migrated gameplay equivalence.
