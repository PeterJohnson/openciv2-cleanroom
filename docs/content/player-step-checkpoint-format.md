# Explicit player steps and task checkpoints

`PlayerStepTask` is the M5 explicit-state player task runtime. Like scenario steps,
it creates a fresh bounded interpreter for each step and retains only declared
state, command correlations and budgets. These metadata bytes do not restore the
world, private interaction, accepted reply, deadline, controller lease or event
subscription. Complete native scenario desktop images compose these bytes through
the [desktop task owner](desktop-scenario-checkpoint-format.md#joint-player-and-scenario-tasks-oc2dsk02).
Ordinary desktop images compose it through OC2DSP01. Hotseat step-task rebinding
and the OC2HPT01 multi-seat archive compose into desktop OC2DHT02 files.
Existing coroutine player tasks retain their separate in-process behavior.

The trusted host selects `ScriptProfile.PlayerSteps` and a nonzero unsigned
state-schema version. The client must be an exclusive automation binding with
ordinary player access. Source returns one function, for example:

```lua
return function(state)
    if state.phase == 'start' then
        return {next='finish', data={requested=true}, command='turn.end'}
    end
    assert(state.previous.status == 'Completed')
    return {done=true, data=state.data}
end
```

The context and transition/data syntax match the
[scenario step contract](scenario-step-checkpoint-format.md#step-source):
`phase`, exact decimal-string `version`, bounded scalar `data`, and the preceding
command's typed `previous` result. Names contain 1–64 lower-case ASCII letters,
digits, dot, underscore or hyphen, starting with a letter. State has at most 64
fields and 8 KiB of canonical JSON; text values are at most 1 KiB, integers are
signed i32, and Boolean values are supported. Store exact larger IDs or notice
cursors as strings. Interpreter globals and closures never cross steps.

Only ordinary read-only player APIs are exposed: `units_page`, `cities_page`,
`status`, `advances_page`, `notices`, `map_page`, `city_report` and `advisor_report`.
They use the same observer-filtered projections and prepared-report rules as
coroutine tasks. `scenario`, `ui`, imperative commands/replies, logging, waiting
and destructive production-event drains are unavailable. The host independently
rejects forged operations. Instruction and host-call limits apply to source
initialization as well as the returned function.

A transition must contain `data` and either `done=true`, or a named `next` phase
with at most one `command` in the existing console grammar. `ui.dialog` is an
ordinary allowed command; its recipient frontend replies through the existing
private interaction. All transition fields and data are validated before command
admission. Rejected admission stops the task without an implicit retry. For
accepted commands, the host retains the ID and proposed next phase/data in the
same owner call, before any checkpoint boundary. It waits for that exact command
to finish and passes the current retained result to the next step. Waiting and
pausing do not spend interpreter resume budgets. Cancellation retains already
accepted effects; the owner must continue servicing accepted cancellation and
required private replies.

## Metadata and reconciliation

`PlayerStepCheckpointCodec` uses `OC2PST01` (eight ASCII bytes), canonical UTF-8
JSON, then SHA-256 over the prefix and body. The total size is at most 32 KiB.
Unknown, duplicate, missing/noncanonical fields, invalid budgets, invalid IDs and
integrity failures reject. The fields are:

- Full player client identity, API version 1, exact UTF-8 source SHA-256 and state version.
- Script limits/status, phase, canonical explicit data, and bounded error text.
- Ordered retained command IDs, pending/previous command IDs, submission cursor,
  interpreter resume count and command attempt count.

`IPlayerClient.SubmissionCursor` is the last command ID submitted through that
live lease, including rejected admission, or zero before its first submission.
It is independent of other controllers. A new task requires a fresh lease.
Capture requires an interpreter-free boundary and an unchanged exclusive cursor.
Restore requires the exact same identity, source hash, API/state versions and
cursor, and every retained result must still be available. Only the pending
command may be nonterminal. Neither a completed effect nor an accepted reply is
reconstructed or submitted again. Changed/missing metadata must leave the task
stopped; it cannot imply a full resume from an ordinary classic save.

`Detach` transfers ownership to captured metadata without cancelling the command;
the host must retain the session and restore exactly one task. A checkpoint taken
before a newer submission is stale, including when that newer submission was
rejected. Missing/retired command records and revoked/replaced leases reject.
These checks reconcile live retained state. An eventual desktop owner format must
also preserve the exclusive cursor, command/interaction state and event cursors;
this task codec alone is not that owner format.


## Hotseat rebinding and OC2PST02

The host suspends a live step task only after the outgoing lease has been revoked.
Suspended ticks neither poll results nor run Lua. If a pure step was still being
evaluated, its interpreter and uncommitted observation/reply scratch are discarded;
its last committed phase/data, admitted commands and spent resource budgets remain.
On return that phase starts a fresh interpreter and reads current authorized state.
No command is issued until a complete validated transition is accepted atomically.
Explicit pause remains in effect across suspension and rebinding. Pausing also
discards any unfinished pure interpreter, so every pause is a save boundary;
spent resume budgets and committed data remain unchanged.

Rebinding requires a fresh exclusive automation lease (submission cursor zero)
for the exact original runtime/session/participant/observer/access scope, with a
new controller identity. Retained command results are reconciled before replacing
the task's binding. Wrong seats, changed observers, replaced sessions, used leases
and missing receipts reject without resuming. Cancelled/completed tasks cannot be
revived. Targets carried in explicit state still undergo normal live validation.

The task retains the greatest submission cursor from its earlier bindings as
`InheritedSubmissionCursor`. Current submissions must exceed that inherited bound;
the inherited bound must identify one of the retained accepted commands (rejected
submission stops a task before it could rebind).
All retained command IDs must be positive, ordered and at most the greater of the
current and inherited cursors. The current lease cursor must still match exactly
on capture and restore, including rejected submissions. Repeated handoff before
any new submission preserves the inherited bound.

A nonzero inherited cursor uses `OC2PST02`: eight magic bytes, canonical UTF-8 JSON
with `Task` (the exact OC2PST01 JSON object) followed by the unsigned u64
`InheritedSubmissionCursor`, then SHA-256 of the prefix/body. The existing 32 KiB
limit and canonical-field checks apply. Zero inherited cursor continues to encode
as version 1; version 2 with zero rejects as noncanonical. This preserves existing
version 1 files while binding receipts from earlier controllers to the returning
player. Suspended tasks cannot capture through their revoked lease.

`CaptureSuspended` instead captures inert explicit state without accessing a
client. `RestoreSuspended` validates source/schema and metadata and creates no
interpreter or capability. The enclosing host must first validate the identity
and command references against its exact engine image. A returning authenticated
seat still needs a fresh matching lease and ordinary receipt reconciliation;
restoration cannot revive a terminal task. This is not itself a desktop file.

## Multi-seat archive: OC2HPT01

`HotseatPlayerCheckpointCodec` joins an inert source archive and up to eight
per-seat task records to an independently encoded `NativeHotseatOwnerState`.
It does not execute source, approve scripts, authenticate a participant or create
player capabilities. Full desktop file packaging and installation use OC2DHT02.

The image uses eight ASCII magic bytes `OC2HPT01`, the fields below, then SHA-256
over the preceding bytes. Integers are little-endian; strings are strict UTF-8
with signed i32 byte lengths. Total size is at most 1 MiB.

1. Script name (1,024-byte limit), source (65,536-byte limit), u32 nonzero state
   schema, and u8 seat count (0–8). Source naming follows the ordinary player
   archive contract; whitespace-only names and embedded NUL reject.
2. Each seat, in strictly increasing participant-ID order: u64 participant ID,
   u8 status, u8 optional-detail flag and optional text (16,384-byte limit),
   u8 suspended flag, u8 task-present flag, and optional i32-length-prefixed
   OC2PST01/02 task bytes (32 KiB limit).

Flags must be 0 or 1. Status values 0–6 mean Ready, Running, Paused, Completed,
Failed, Cancelled and Stopped. A missing task cannot be Running, Paused or
suspended. Present task status must match, except Stopped represents a cancelled
departed player's task. Unvisited seats are implicitly Ready under the archived
definition; saved terminal UI state does not imply restarting a task.

Every seat must belong to the engine's retained roster. Present tasks have the
exact archived source hash/schema and their seat's participant identity, with
unique controllers. Nonsuspended tasks exhaustively match the engine's active
automation identities and exact submission cursors. Suspended identities must
have no active grant. All identities match the engine runtime/session and roster
observer and precede its next controller counter.

Every referenced command must still exist with that player's observer/access.
Only the pending command may be unfinished, and suspended-seat commands must all
be terminal. Commands submitted by the saved controller cannot exceed its exact
cursor. Inherited commands must have an earlier controller and be within the
inherited cursor. Every retained command submitted through the saved controller
must appear in the task; its cursor cannot identify another player's/controller's
command or a host operation. Unknown, duplicate, missing, stale or inconsistent
metadata rejects before activation. Checksums detect corruption; they are not
script approval or cryptographic authentication of an archive.
