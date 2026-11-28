# Native scenario engine owner: OC2OWN01 / OC2OWN02

Version 1 persists `NativeScenarioOwnerState` at settled F04 human input,
including pending S02 scenario commands. It joins the independently specified
world/process, RNG, content archive and scenario command components with retained
Session, round and classic adapter metadata. It does not encode Lua VM stacks,
explicit task checkpoints, external presentation/device state or an enclosing
desktop save transaction. Those remain host responsibilities. A valid checksum
never authorizes a saved scenario grant.

Version 2 adds an ordinary S02 turn-entry event awaiting text acknowledgment,
including a reply accepted but not yet executed. Settled-input saves continue to
encode as version 1, preserving its exact field order and readability. Nested
mechanic decisions, other turn stages and arbitrary name callbacks remain outside
this event checkpoint profile.

## Envelope

All integers are little endian. The eight ASCII magic bytes `OC2OWN01` or `OC2OWN02` are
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

The version 1 root sequence is:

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

## Version 2 pending round extension

Version 2 preserves every base field encoding. Root field 3, `SinglePlayerInputState`,
is absent (u8 zero), and a required `PendingRoundCommand` record follows activated
script IDs. Version 1 requires input state and has no extension. Changing only the
magic cannot turn one boundary into the other. The
[extension schema](native-owner-round-state-schema.json) defines all added fields
in wire order; enum widths there override their CLR underlying widths.

The extension retains the command actor, request, exact descriptor, current update
and committed effects, optional accepted input, and the explicit round/turn-entry/
trigger/dispatch stack. It stores no VM, delegates or execution factory. A current
text acknowledgment must match its private interaction exactly. Its original
interaction and command IDs remain live after restore. An accepted choice or
cancellation instead has Pending status, no current interaction and exactly one
queued input. A prior local controller may remain as an accepted reply's provenance
after revocation; restoring it does not create a lease. Text acknowledgments have
no timeout/default policy, so this extension does not admit queued timeout inputs.

The pending round command is excluded from terminal player history. Its round call
must match the owner's retained call and completed-round counter. Other pending
player/scenario commands, extra active player bindings and extra world pins reject
capture. Scenario authority/history can coexist, but its separate OC2CMD01 ready
queue contains only scenario work. The complete owner saves the player input
separately. Runtime counters, saved update queues and delivery cursors span both
command components.

Restore stages a fresh owner, restores scenario history/authority, and recreates
the round command wrapper with its existing segment. It does not rerun admission,
End Turn mutations, execution factories, global/outcome processing, earlier event
passes, text preparation or media. The saved stop-request flag survives graph
construction. Queueing or pumping the saved input remains a later host action.

## Admission and installation

Metadata must describe one local player frontend. IDs and command/interaction
counters, player requests/descriptors, private prompt recipients,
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
it as a complete desktop continuation. The desktop task envelope may carry either owner version. All declared tasks must
still be at a supported checkpoint; coroutine and scripted autosave guards remain.

These are native engine persistence contracts. They do not redefine classic
F06 bytes or establish independent original-game compatibility evidence.
