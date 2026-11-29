# Scenario command state

`ScenarioCommandStateCodec` stores the Session-owned portion of a scenario
continuation. It does not contain a world, process, RNG, round, player-controller
queues, content archive or script task checkpoint. Decoding yields inert owned
data. `RestoreScenarioCommands` still requires a separately staged matching
session and independent host approval of every saved scenario identity and grant.
A checksum establishes integrity, not authority or source authenticity.

The OC2CMD01 profile admits `scenario.change-money`, `scenario.make-aggression`, `scenario.order-unit`, the
three declared-value setters, and `scenario.dialog`, with
one nonterminal scenario command globally. It preserves active leases and revoked
leases still referenced by retained commands, including queued accepted replies.
Presence of this component retains the session's authority-used latch, even when
all bindings and commands have subsequently been retired.
It does not encode a coroutine, callback, engine object or arbitrary continuation.
The enclosing native owner and desktop task images compose this component with
the world and producer checkpoints; this component alone is not a full save.

## Encoding

All integers are little-endian. Boolean and presence tags are one byte, exactly
0 or 1. `text` is a nonnegative i32 UTF-16 code-unit count followed by those u16
units, without normalization or replacement. Lists start with a nonnegative i32
count. Optional values have a presence tag followed by the value when present.
There is no padding or implicit platform object layout.

The outer sequence is:

1. Eight ASCII bytes `OC2CMD01`.
2. Nine u64 fields: runtime ID, session ID, next session ID, next participant ID,
   next controller ID, next command ID, next interaction ID, observation revision,
   captured monotonic milliseconds.
3. Participant list. Each entry is participant ID u64 and civilization u8.
   This profile has no peer connections.
4. Scenario binding list. Each entry has controller ID u64, scenario ID text,
   script SHA-256 text, API version u32, active boolean, submission cursor u64,
   read-scope i32, an operation-name text list, and a recipient list. Each recipient
   is participant ID u64 and civilization u8. Runtime/session IDs are inherited
   from the header. Operation and recipient order is preserved.
5. Command list. Each entry has owner controller ID u64, command ID u64, request
   name text, request named values, status u8, result code text, result named
   values, committed effects, dialog-started boolean, and optional interaction.
   Each effect has index u64, name text and named values. An interaction has ID
   u64, recipient u64, observer civilization u8 and optional deadline u64. Its
   prompt/options/default/text field are derived from the retained request using
   the same pure specification builder as normal dialog execution. Encoding
   rejects a snapshot whose interaction differs from that specification.
6. Ready-input list, preserving queue order. Each entry has command ID u64,
   input-kind u8, optional choice i32, optional source actor, and optional text.
   A source actor has participant ID u64, civilization u8, optional controller ID
   u64 and access-class u8. Peer sources are outside this profile.
7. SHA-256 of all preceding bytes, as 32 raw bytes. No trailing bytes are allowed.

Named values are a list of name text, tag u8 and payload. Tags use the Contracts
`ValueKind` values: 0 integer i32, 1 canonical boolean, 2 text, 3 civilization u8,
4 unit target (slot u16, token u32), 5 city target (slot u16, token u32). Request
and completed-result schemas still constrain which alternatives a command can
use. Failed-command diagnostic values retain the same bounded union.

Status values use `CommandStatus`: 1 Pending, 2 AwaitingInteraction, 3 Completed,
4 Cancelled, 5 Failed. Rejected submissions advance the binding cursor but do not
create command records. Input kinds use `OperationInputKind`: 0 Begin, 2 Choice,
3 Cancel, 4 Timeout. Proceed is outside this profile. Access classes are 0 Player
and 1 Developer. Read scope retains its declared `ScenarioReadScope` bit mask.

## Admission and ownership

The component is at most 32 MiB, including integrity bytes. It admits at most 256
participants, 256 retained bindings, 64 command records per binding (16,384 total),
16,384 ready entries, 32 named values per list and 32,768 UTF-16 units per text.
Operation lists contain only supported descriptors; recipient lists have
at most 256 unique participants. A treasury command has at most one committed
effect; a dialog has none. Limits apply before large allocations. The ordinary
authored-dialog parser's UTF-8, option, text, timeout and JSON limits also apply.

Participant, binding and command entries are in strictly ascending, positive ID
order below their next counters. Runtime/session IDs are nonzero, and the session
is below its next counter. Exhausted u64 next-counter sentinels are preserved.
Scenario names, lowercase SHA-256 identities, API version 1 and grants satisfy
the activation contract. Historical recipients may have left or changed seats;
only a currently waiting prompt requires the current matching recipient seat.
Every command references one retained binding and an operation in its grant.
Its ID is no greater than that lease's submission cursor. Positive cursors are
unique, below the next command ID and cannot name another lease's command.

A pending unstarted command has exactly one empty Begin input and an active
issuer. A waiting dialog has a started continuation, a live private interaction
and no ready input. A started pending dialog has no interaction and exactly one
accepted choice, cancellation or timeout. Accepted choices require an explicit
local recipient actor, a valid option and the required bounded text. Timeouts
retain exactly the declared default and its initial submitted text, if any.
Accepted input remains valid when its issuer is revoked or its recipient later
changes seats; restoration does not ask the recipient again.

Terminal records have no continuation or interaction. A cancelled unstarted
command has no result or committed effect but may still have its original Begin
entry queued; normal advancement skips that entry without executing it. Other
terminal records have no ready input.
Duplicate/unknown ready IDs, impossible lifecycle combinations, altered prompt
content, invalid recipients, result schemas, defaults and treasury effect/result
relationships reject before the decoded snapshot is exposed.

Deadline values remain absolute within the saved clock domain. A deadline's
remaining duration cannot exceed its declared timeout. Restoration rebases that
remaining duration onto the destination clock, with overflow checked before
publication; elapsed time outside the owner does not count. Expired pending
deadlines remain due. An accepted queued timeout has no live deadline to schedule
again. Clock reads and parsing do not execute the scenario or consume gameplay RNG.

This format is an implementation contract derived from the repository's scenario
client and explicit continuation design, not an original-game file format or
independent original-game behavior capture.

For `scenario.order-unit`, queued requests retain the unit slot/token, expected
civilization and integer destination. A completed result is 0 or 1 and equals the
number of committed effects. Its one possible effect has the command name and
exact request arguments. It cannot retain an interaction or a started dialog.
World-dependent target checks occur at execution, including after restoration;
the inert codec does not assume that a queued target still exists.

For `scenario.make-aggression`, queued requests retain explicit `who` and `whom`
civilizations. S02 live/alive validation occurs when executing, including after
restoration. A completed result contains `result` (0/1) and `invoked` (Boolean).
`invoked` agrees with the presence of its single effect, whose name and values
match the request exactly; an uninvoked action must return zero. V04 may change
treaties while returning zero, so `result` does not equal the effect count.
Queued and terminal records use the existing lifecycle and encoding; there is no
retained nested decision or different-civilization requirement for this action.


## OC2CMD02 technology continuation

Images containing a `scenario.give-technology` command use magic `OC2CMD02`.
Images without technology or creation commands still encode OC2CMD01. The header, binding,
participant, ready-input and checksum sequences remain as above. A version-01
image containing a technology command rejects, including terminal records.

For every command in version 02, insert an optional technology continuation
immediately after the dialog-started Boolean. Its presence is a canonical byte.
When present, encode a required `ResearchGrantState` and required
`InteractionSpec`, using the explicit OC2OWN03 value definitions in
[native owner state](native-owner-state-format.md). These values include their
existing presence tags; required values cannot be absent. The grant contains
resolved civilization/advance/source, quiet flag, call identity, retained phase,
first-discovery flag, optional emissary/government/recursive Library state and
presentation failures. Its prompt is already prepared; decoding or restoring it
must not rerun intelligence calculations. Nesting is bounded by V03's 64-level
checkpoint limit and all data remains inside this component's 32 MiB budget.

Technology request arguments are `civilization` (civilization) and `advance`
(nonnegative integer). The first effect has the command name and exact request
arguments; it records invocation before V03 executes its storage/effect prefix.
Later effects may be `government.revolution_started`, with one integer
`civilization` in 1–7. Indices are consecutive from 1; at most 65 effects are
admitted. A completed result has integer `result`, zero without invocation and
one with it. A failed command can retain invocation and later effects. An
unstarted cancellation has none. No terminal record retains a grant or prompt.

A started command's grant must match its request, use source 0, quiet false,
retained children and call identity `scenario-technology/{session}/{command}`
with invariant decimal IDs. Initial/completed grant phases cannot be pending.
The existing V03 validation applies recursively. The prepared prompt's observer
comes from the leaf government/emissary child and must match a declared recipient;
choices/options must match that child. It has no timeout/default or text input.
A waiting interaction uses that exact prompt, a live matching recipient seat,
an active issuer and no ready input. A withdrawn prompt has exactly one accepted
Choice or Cancel input; the original recipient identity and controller are
validated even after revocation or a later seat change. The dialog-started flag
remains false. Unstarted technology commands retain the ordinary Begin input and
no effect or grant. Reusing a grant with another operation, changing its operands,
downgrading the framing, and impossible effect/result/input combinations reject.


## OC2CMD03 creation continuation

Images containing `scenario.create-unit` use `OC2CMD03`, with the version-02
technology slot followed by an optional creation slot in every command. The
creation slot is a Boolean; when present, an i32 byte count and complete
[OC2CON01](native-contact-state-format.md) scenario-creation root precede a required
`InteractionSpec` in the existing OC2OWN03 layout. The contact component retains
its own checksum and 8 MiB budget; the command component remains bounded to 32 MiB.
Older version-01/02 queued and terminal creation records still decode.

The creation root must contain the exact resolved request operands, no event
identity, the Creation phase and invariant call identity
`scenario-creation/{session}/{command}`. Its actual nested contact tree owns the
pending decision. A read-only projection validates the saved prompt's recipient,
choice order, cancellation policy and option values without running gameplay,
reading live rules or regenerating intelligence. Prompt text and labels are
retained presentation. There is no deadline, default, target, text input, city
report or power history. Waiting and accepted private inputs obey the same
recipient, lease, seat and controller rules as version 02.

The invocation receipt has the command name and exact arguments. It occurs once
after the first creation slice, so nested government effects may precede it.
Other effects must be `government.revolution_started` with one integer
`civilization` in 1–7. Indices are consecutive from 1 and the ledger is bounded
to 65,536 entries. An active creation requires its invocation receipt; queued
creation has none. Terminal result fields are `result` (0/1), `invoked` (Boolean)
and a unit target exactly when result is 1. Invocation need not succeed: allocation
failure returns zero after invocation. A historical target may already be stale,
including a wrapped zero token. Terminal records have no creation child.

The prepared decision and already accepted input survive full native-owner
restoration without reallocating the unit, repeating revelation or duplicating
the invocation receipt. Creation paused at a scheduler boundary without a
private decision remains outside this profile, as do creation children of Session
round-event/trigger adapters. Their guards remain explicit.
