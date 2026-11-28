# Explicit player steps and task checkpoints

`PlayerStepTask` is the M5 explicit-state player task runtime. Like scenario steps,
it creates a fresh bounded interpreter for each step and retains only declared
state, command correlations and budgets. These metadata bytes do not restore the
world, private interaction, accepted reply, deadline, controller lease or event
subscription. Complete native scenario desktop images compose these bytes through
the [desktop task owner](desktop-scenario-checkpoint-format.md#joint-player-and-scenario-tasks-oc2dsk02).
Ordinary-game full task persistence and hotseat step-task rebinding remain open.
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
