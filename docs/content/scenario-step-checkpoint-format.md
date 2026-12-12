# Explicit scenario steps and task checkpoints

Status: shared M5 task runtime and metadata codec. This task metadata alone does
not restore a world, Session lease, command continuation, deadline or event queue.
Declared catalogs can explicitly select `steps` and a state version; omitted
execution still selects the coroutine profile.

The desktop task adapter joins this checkpoint to exact world/round/RNG/content
and authority in [OC2TASK1](declared-scenario-checkpoint-format.md). The optional
desktop host installs that state with retained view inputs through
[OC2DSK01](desktop-scenario-checkpoint-format.md). See the [desktop audit](../m5-acceptance.md) for pending
events and qualified replay roots. Coroutine stacks remain unsupported.

## Step source

`ScenarioStepTask` uses the separately selected `ScenarioSteps` interpreter profile.
The exact source hash and scenario API 1 must match a fresh host-issued lease.
The host supplies a nonzero unsigned state-schema version. Source returns a function:

```lua
return function(state)
    if state.phase == 'start' then
        return {next='finish', data={paid=true},
                command='scenario.change-money civilization=4 amount=5'}
    end
    assert(state.previous.status == 'Completed' and state.data.paid)
    return {done=true, data=state.data}
end
```

Each step gets a fresh bounded interpreter. Source initialization and the returned
function may make only the existing granted scenario identity and paged observation
calls. There are no imperative commands, replies, logs, waits, dialog calls, file
access or capability acquisition. Host dispatch enforces this independently of
Lua tables and rejects forged operations. Instructions and host-call budgets also
cover source initialization. Script-private globals/closures do not cross steps.

The context contains `phase` (initially `start`), `version` (exact decimal string),
`data` (initially an empty object) and `previous` (the preceding command's ordinary
typed update, or nil). No new gameplay RNG source or draw is introduced.

A returned transition requires `data` and exactly one continuation form:

- `next`: the next phase, optionally with one `command` string in the existing
  descriptor-driven console grammar. The lease's operation/recipient grants still
  apply, including to `scenario.dialog` and its JSON `spec` argument.
- `next` with `waitTurn=true` and no command subscribes once to the next
  global turn. It requires the scenario's `civilizations` read grant.
- `done=true`: finish with the explicit data, without a next phase or command.

Unknown/duplicate fields, malformed data or commands reject before submission.
Rejected command admission fails the task; no command is retried implicitly.
After admission, the task retains the returned command ID and the proposed next
phase/data in the same owner call. A host cannot checkpoint between those two
operations. It disposes the interpreter before publishing a checkpoint boundary.
The next step waits for that exact command to become terminal, then consumes its
result. Waiting and pausing consume no interpreter resume budget. Failed or
cancelled command outcomes are explicit inputs for the next step to handle.

Phase and data-field names contain 1–64 ASCII characters, starting with a lower-
case letter and continuing with lower-case letters, digits, dot, underscore or
hyphen. Data has at most 64 fields; values are signed 32-bit integers, booleans or
UTF-8 strings of at most 1,024 bytes. No tables, arrays, nulls, floats or entity
references are admitted. Encoded and canonical data each fit 8,192 UTF-8 bytes;
canonical keys sort ordinally. A transition fits 32,768 bytes. Existing task limits
apply across all steps, rather than resetting when a new interpreter is created.

## Global turn delivery

A step may return `{next="afterTurn", data=state.data, waitTurn=true}`.
The host captures the current signed 16-bit global turn on the scenario lease
when admitting the transition. The task releases its interpreter and remains
eligible for pause, cancellation and saving. No polling call enters Lua or
spends a resume while the cursor is unchanged. A hotseat handoff in the same
turn does not wake it. The desktop scheduler runs the next phase on its normal
slot at settled human input in the next global turn, after F04 turn entry,
including S02 turn, interval, random and technology dispatch and any required
decisions. It consumes the subscription before starting the step. The task may
then make a new subscription. Private prompts still require a recipient grant.

This is a capacity-one subscription. A change other than one signed increment
(including signed wrap as a valid increment) fails with `scenario_turn_cursor_gap`
before the next step. There is no catch-up loop. Pausing the task does not stop
the world. The cursor measures the stored turn number, so a manual turn edit
is also a change. It does not count acquisitions, successive seats or nested
events. No Lua callback runs inside a V03 grant, Library grant or government
choice. Their owning operations retain existing ordering and failure semantics.

## Capture, detach and reconciliation

Capture is allowed only between interpreters, including while an accepted command
or private dialog waits. It retains source/API/lease identity, schema version,
limits, status, phase, data, pending and previous command IDs, submitted command
IDs, the lease submission cursor, consumed resume/attempt budgets and bounded error
text. Terminal statuses remain terminal after restoration.

`Detach` transfers task ownership without cancelling accepted work. The host must
retain the exclusive lease and command records and restore exactly one task.
Ordinary disposal cancels a running task under existing command semantics;
already accepted replies still settle once, and committed effects survive.
Pause does not freeze Session deadlines. Capture during step evaluation rejects
instead of serializing a coroutine or restarting an unfinished function.

Restore verifies the exact identity/schema, cursor, limits and explicit data before
creating any interpreter. Every retained command must still belong to this lease;
all except the pending command must be terminal. A pending command may already
have completed while the task was detached. Its result is consumed, never
resubmitted. `IScenarioClient.SubmissionCursor` records this lease's latest submission,
including rejected attempts. Another submit invalidates an old checkpoint and
stops a competing task before it can emit another effect. A new step task requires
a fresh lease; an already used lease must use explicit restoration.

The cursor is a reconciliation guard, not a general save transaction or event
cursor. These APIs do not authorize rolling task metadata back while retaining a
later world. A future whole-owner restore must bind the checkpoint to the matching
world, leases, command records, input queue, deadlines and RNG/process state.

## OC2STEP1 envelope

The metadata codec writes eight ASCII magic bytes `OC2STEP1`, canonical UTF-8 JSON
for its version-1 image, then SHA-256 of all preceding bytes. Total size is at most
32,768 bytes. The ordered image fields are `Identity`, `StateVersion`, `Limits`,
`Status`, `Phase`, `Data`, `Pending`, `Previous`, `Commands`, `SubmissionCursor`,
`Resumes`, `Attempts`, `Error` and optional `AfterTurn`. The latter is a signed
16-bit number emitted only for a waiting running/paused task, without a pending
or previous command. Its absence preserves the earlier canonical encoding.
Identity and limits use their named record fields;
command IDs are unsigned integers, optional IDs use JSON null, and status is the
numeric `ScriptStatus`. Data is the canonical JSON object encoded as a string.

Decode checks size, magic, digest, admitted values and exact canonical re-encoding.
Unknown, missing, duplicate or noncanonical fields reject. SHA-256 detects damaged
or mismatched bytes; it does not confer authority. Restoring still requires the
matching private Session lease and its retained command records. Metadata may
contain hidden scenario data and is not frontend console output.
