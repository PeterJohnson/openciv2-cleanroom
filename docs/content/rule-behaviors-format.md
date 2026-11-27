# Ordinary-game behavior definitions

Status: M4a-01 definitions/binding foundation in progress. The portable loader,
identity binder and pure evaluator exist. Generated/loaded owners bind selections,
rule continuations retain sources/identity, and replay rejects mismatches. Desktop
selection/capture is implemented, and C06/W04 callers consume selected policies.
City/upkeep/naval modifiers are integrated; the Lua pilot remains open. Executable hooks are explicitly rejected
until the pilot adapter is qualified. This is not M4a completion.

`openciv2-gameplay/2` retains the six complete operand components, mode, identity,
provenance and source rules of [version 1](gameplay-format.md). It additionally
requires `behaviors: {path,sha256}` and `hooks: []`. The current hook list must be
empty; a nonempty list fails before any source execution. The new component must
have a distinct contained path and backing identity, and its exact bytes must
match the descriptor. No adjacent-file discovery or field-level merge occurs.
Version 1 explicitly selects the bundled classic behavior definitions and no hooks,
without requesting a behavior file from its resolver.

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
