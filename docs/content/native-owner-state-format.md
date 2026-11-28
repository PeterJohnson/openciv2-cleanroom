# Native scenario engine owner: OC2OWN01

This version persists `NativeScenarioOwnerState` at settled F04 human input,
including pending S02 scenario commands. It joins the independently specified
world/process, RNG, content archive and scenario command components with retained
Session, round and classic adapter metadata. It does not encode Lua VM stacks,
explicit task checkpoints, external presentation/device state or an enclosing
desktop save transaction. Those remain host responsibilities. A valid checksum
never authorizes a saved scenario grant.

## Envelope

All integers are little endian. The eight ASCII magic bytes `OC2OWN01` are
followed by six blocks in this order. Each block is an i32 byte length followed
by exactly that many bytes. A final SHA-256 covers everything preceding it.
Trailing bytes are invalid.

| Block | Contents | Maximum bytes |
| --- | --- | --- |
| World | Exact OC2WLD01 process/world container | `NativeWorldCodec.MaximumBytes` |
| Gameplay RNG | `openciv2-random-checkpoint/2` | 16 MiB |
| Presentation RNG | `openciv2-random-checkpoint/2` | 16 MiB |
| Content | OC2PACK1 source archive | `ContentArchiveCodec.MaximumBytes` |
| Commands | OC2CMD01 scenario state, or zero bytes if authority was never used | 32 MiB |
| Metadata | Fields below | 64 MiB |

The complete size limit is the sum of these six maxima plus 64 bytes. Decode
checks outer and world-container integrity, decodes the content/RNG/command
components and validates metadata. The caller may explicitly increase the RNG
replay limit; the default is one million draws. Full world schema and executable
binding checks run during `RestoreNativeScenarioOwner`, when the host supplies
matching bindings. Envelope decode neither creates a session nor executes rules,
setup, events, commands, tasks or RNG draws. It copies input storage.

## Metadata

The root sequence is:

1. `SinglePlayerOwnerState` (required): frontend identity and counters, terminal
   player command history, queued updates and effect-delivery cursors, private
   notices, prepared city and advisor reports.
2. `ClassicFileSnapshot` (required): paths and selection scratch, starting
   positions, layout/cursor, opaque record/map data and imported event bytes.
3. `SinglePlayerInputState` (required): accepted-input latch and retained round,
   human phase and optional active-unit-cycle locals.
4. `NativeEventBindingState` (required): source owner/receipt, ordered authored
   event IDs and the original rule definitions/civilization names used to bind
   them. These inputs remain distinct from mutable live rules/names.
5. Initial `GameRuleIdentity` (required).
6. Live `GameRuleIdentity` (required).
7. `PreferenceSnapshot`, including opaque imported ordinary preference fields.
8. Scenario ID (required string).
9. Retained call scope (required string).
10. Scripts-enabled flag.
11. Activated script IDs (required string list). This records identity, not task
    phase/data or a promise that a script has resumed.

The closed [v1 field schema](native-owner-state-schema.json) lists every admitted
type and member in wire order. The checked-in codec uses explicit reads/writes;
CLR layout, reflection, assembly names and arbitrary type activation do not
participate in decoding. Adding or changing a field/tag requires a format version
change, not a silent reinterpretation of this schema.

- Primitive integers use their stated System width. Signed integers preserve
  two's-complement bits. Boolean values and nullable-value presence use u8 0/1.
- Enums use their specified underlying integer type. Domain checks apply to
  Session authority and command lifecycle; opaque classic scalar values are
  retained without gameplay normalization.
- Strings use i32 UTF-16 unit count then u16 units. `-1` is null; other negative
  lengths are invalid. NUL, supplementary pairs and lone surrogates survive.
  Maximum string length is 65,536 units.
- Lists use i32 element count then elements. `-1` is null; other negative lengths
  are invalid. Maximum count is 1,048,576, also bounded by remaining bytes and the
  metadata budget. Required lists and reference elements cannot be null.
- Reference records use a u8 presence flag followed by members. Value records
  contain members directly. A member marked optional may be null; required
  members and root records reject missing data. Nullable value types use a
  presence flag before the underlying value.
- Inline arrays contain their fixed number of elements, without a count.
- `CommandValue` and `AdvisorReport` use u8 tags: 0 is null; tags 1 onward follow
  their schema's ordered variants. The selected concrete reference record then
  uses its own presence flag and fields. Unknown tags are invalid. The format
  includes all nine advisor report alternatives and complete city report facts;
  restoration must not recompute them.
- Original event-binding `RuleDefinitions` use a presence flag and length-prefixed
  OC2PRC01 carrier. Only the definition tables/behavior tree are populated;
  all other process fields have default values and executable bindings are
  absent. Decode requires exact re-encoding of this carrier, rejecting unrelated
  process data. This shares the bounded rule-tree codec with live process state.

## Admission and installation

Metadata must describe one local player frontend. IDs and command/interaction
counters, terminal player requests/descriptors, private prompt recipients,
scenario authority/counter agreement, command references and delivery cursors are
checked. Duplicate command/report/notice/opaque-record keys are invalid. Round
and human-input bounds use the actual continuation validators. Opaque region and
civilization backing lengths are checked; restored maps additionally validate
allocation-specific lengths against the restored world.

Scenario authorizations are derived from the decoded OC2CMD01 component, never
inferred from the archived script list. The trusted host must explicitly approve
them, then stage a separate owner using `RestoreNativeScenarioOwner`. That join
checks content/rule/event identity, rebinds opaque bytes to fresh lifetimes and
restores retained commands without replaying effects. Failures discard the
candidate. The host must restore task and presentation state before installing
it as a complete desktop continuation. Existing scripted save guards remain
active until those joins are implemented.

These are native engine persistence contracts. They do not redefine classic
F06 bytes or establish independent original-game compatibility evidence.
