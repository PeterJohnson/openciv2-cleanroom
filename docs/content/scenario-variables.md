# Declared native scenario values

This M5 extension supplies persistent inputs to the existing rule evaluator and
pure hooks. It does not change classic S01/S02 data or add event subscriptions.
Only a native scenario owner admits these declarations. Ordinary generated and
loaded game selection rejects them before installation.

## Declarations and binding

A selected gameplay bundle may use `openciv2-rule-behaviors/2`. It retains every
required field and rule site of version 1 and requires one additional `scenario`
object. For example:

```json
{
  "version": 3,
  "variables": [
    {"id": "campaign.open", "initial": false},
    {"id": "campaign.phase", "initial": 0},
    {"id": "campaign.title", "initial": "Arrival"}
  ]
}
```

The schema version is an integer 1–2,147,483,647. There are 1–128 declarations;
each ID is unique, starts with a lowercase ASCII letter and contains only lowercase
ASCII letters, digits, `.`, `_` and `-`, up to 128 characters. Binding sorts IDs
ordinally. Each initial scalar declares a fixed type: signed int32, Boolean, or
text of at most 256 UTF-16 code units. Null, arrays, objects and floating point
values are not admitted. Exact resources, hashes, schema version, initial values
and conditions participate in the existing gameplay archive and rule identity.
Declaration order remains part of the canonical source-document fingerprint.

Version 2 adds these Boolean facts at existing condition sites:

```json
{"scenarioEquals": {"id": "campaign.open", "value": true}}
{"scenarioAtLeast": {"id": "campaign.phase", "value": 2}}
```

Equality requires the declared scalar type and compares text ordinally. Threshold
comparison requires an integer variable and int32 operand. Undeclared or wrongly
typed references reject binding. The same leaf facts may be explicitly declared
as inputs to pure Lua rule hooks or whole calculations. A hook receives only the
evaluated Boolean; it cannot read the mutable variable store. Condition reads
consume no RNG, change no state and use the current value when the owning mechanic
reaches the site. Missing or mismatched world declarations fail evaluation.
Rejection explanations identify a rule requirement without returning its hidden
current value. Version 1 behavior documents do not admit scenario facts.

The [JSON Schema](schemas/rule-behaviors-v2.schema.json) checks document shape.
The runtime additionally checks duplicate IDs, type/reference binding, UTF-16
lengths and existing condition-tree budgets. There is no implicit migration or
runtime schema replacement.

## Authority and mutation

`IScenarioClient.Variables` and Lua `scenario.variables_page(offset, limit, revision)`
require the separate `variables` read grant (bit 16; previous bits are unchanged).
Pages contain owned `{id,value}` entries in ordinal ID order and use the existing
Session revision/stale-page contract. The variable store's own revision counts
changed values, not page reads or all Session changes. An undeclared store is an
empty page. Player bindings cannot access this observation.

Three separately granted commands accept `name` and `value`:
`scenario.set-integer`, `scenario.set-boolean`, and `scenario.set-text`.
Submission checks declaration, scalar type and bounds. The queued operation
rechecks authority before writing. One changed value emits one named effect and
returns `changed=true`; setting the same value emits no effect and returns
`changed=false`. Changed writes increment the store's u64 revision once. At
revision exhaustion a changed write fails before mutation; unchanged writes still
succeed. Commands share existing serialization, cancellation and retained-history
limits. Neither player nor developer player bindings acquire this capability.

## Checkpoints and replay

Fresh native entry initializes the declared defaults once. Complete native owner
checkpoints retain the schema, current values and revision, alongside queued and
completed variable commands. Restore validates schema/world/process agreement
and pending command names/types before publishing a candidate. It does not rerun
earlier writes or reset values while restoring a private decision. Queued writes
remain queued and execute once. Explicit step tasks can continue after restoring
the desktop task/engine checkpoint; coroutine stacks remain unsupported.

The command journal records writes through the existing scenario submission path.
Replay executes recorded operations and choices without producer Lua. The audit
includes exact variable state, and the final native world digest includes it.
Classic exports do not encode this extension and are recovery artifacts. The
older quiescent native continuation can reconstruct declared defaults, but its
existing authority-used guard rejects saving a session after scenario activation.
Changed values require the full native owner/task checkpoint.

## OC2VAR01 component

All integers are little-endian. The image is at most 256 KiB:

1. Eight ASCII magic bytes `OC2VAR01`.
2. Schema version u32, declaration count i32 (1–128).
3. For each declaration in ordinal ID order: ID text and initial scalar.
4. Current revision u64, followed by one current scalar per declaration.
5. SHA-256 of all preceding bytes.

Text uses an i32 UTF-16 code-unit count followed by u16 code units. IDs have at
most 128 units; scalar text has at most 256. Native text retains NUL and isolated
surrogates. Scalar tags are u8: 0 followed by int32, 1 followed by canonical Boolean
u8 0/1, or 2 followed by text. Current types must match declarations. Invalid
counts, tags, versions, IDs, types, lengths, integrity or trailing bytes reject.

`OC2PRC02` retains the existing process field sequence and adds a length-prefixed
OC2VAR01 image after bound behaviors, before its digest. That image contains only
defaults and revision zero; mutable process declarations reject. Scenario condition
nodes append their compared tagged scalar after their existing child list.
`OC2WLD02` retains the six existing world components and adds a seventh
length-prefixed OC2VAR01 block for current state before the outer digest. Its
schema must equal the process schema. The total world budget adds four bytes plus
the variable component maximum. Owners with no declarations continue to emit
unchanged OC2PRC01/OC2WLD01 images.
